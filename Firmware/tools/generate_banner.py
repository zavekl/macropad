import argparse
from dataclasses import dataclass
from math import sin
from pathlib import Path
from random import Random
import struct
from zipfile import ZipFile, ZIP_DEFLATED
import zlib

WIDTH, HEIGHT, FRAMES, INTERVAL = 240, 48, 32, 100
GROUND = 43
VARIANTS = 9
PLOTS = (
    "Patrouille et salut", "Course contre une nuée", "Embuscade derrière un rocher",
    "Tir de couverture", "Chasse au gros blindé", "Saut au-dessus du Terminide",
    "Duel de tir croisé", "Ricochet sur blindage", "Recul du lance-roquettes",
    "Chaîne électrique mal orientée", "Tourelle qui pivote du mauvais côté",
    "Drone qui confond les cibles", "Chute de Hellpod sur le guetteur",
    "Deux Hellpods et un survivant", "Largage de ravitaillement sur la cible",
    "Frappes Eagle et recul de surprise", "Laser orbital qui balaie le terrain",
    "Barrage orbital au mauvais repère", "Diversion au leurre", "Le drapeau tient debout",
    "Mine et envol du chargeur", "Flamme et panique", "Démembrement électrique du robot",
    "Caisson de ravitaillement sur le char", "Pont qui lâche sous un colosse",
    "Projectile plasma et disparition de la soucoupe", "Grenade qui rebondit",
    "Double ricochet sur un bouclier", "Piège givrant et éclats",
    "Duel de sabre avec un robot", "Rocher en mouvement", "Charge avortée par un laser",
    "Invisible jusqu’au reflet", "Flaque acide et glissade",
    "Sniper contre un volant", "Panne de tourelle et tir de secours",
)
BIOMES = (
    ("Crépuscule", (0x111C37, 0x385173, 0x51677C, 0x242C3F)),
    ("Désert", (0x522E2A, 0xAA6252, 0xC58565, 0x503B3B)),
    ("Glace", (0x23364D, 0x4F758F, 0x799CAB, 0x354A65)),
    ("Jungle", (0x122F30, 0x436053, 0x678069, 0x243C38)),
    ("Lave", (0x32202C, 0x593541, 0x8B5153, 0x3E293A)),
    ("Tempête", (0x2F293D, 0x665679, 0x837788, 0x3D374C)),
    ("Nuit", (0x101A30, 0x273660, 0x465481, 0x262940)),
    ("Ruines", (0x242A34, 0x4E6169, 0x7B8985, 0x383B43)),
)
ENEMIES = (
    ("Terminide vif", (0x9E642D, 0xE0A64E)), ("Terminide blindé", (0x754F37, 0xC08C5B)),
    ("Automate léger", (0x6B737C, 0x9FA8AD)), ("Automate lourd", (0x54596C, 0x9799AA)),
    ("Soucoupe Illuminate", (0x544B83, 0xA7A1E2)), ("Marcheur Illuminate", (0x425D73, 0x8DD3DD)),
    ("Cracheur à sac acide", (0x4F6A34, 0xA7D45D)), ("Volant à grandes ailes", (0x7B4544, 0xDA8581)),
    ("Rôdeur à pinces", (0x545277, 0xAB9ED4)), ("Colosse à carapace", (0x67463A, 0xB99672)),
    ("Char à chenilles", (0x535A67, 0xA5B5AA)), ("Automate à bouclier", (0x66505C, 0xC19CA5)),
)
WEAPONS = ("Fusil Liberator", "Pompe Breaker", "Laser Scythe", "Arc Thrower",
           "Lance-flammes FLAM-40", "Roquettes EAT-17", "Mitrailleuse Stalwart", "Plasma Scorcher")
FIXED_WEAPONS = {8:5, 9:3, 16:2, 21:4, 22:3, 25:7, 27:2, 31:2, 34:0}
FIXED_ENEMIES = {5:0, 20:1, 21:0, 22:3, 23:10, 24:9, 25:4,
                 27:11, 29:2, 31:5, 32:8, 33:6, 34:7, 35:1}
PLOTS_WITHOUT_ENEMY = {0}
# Fond, horizon, terrain éclairé, sol, contour, armure, acier, visière,
# jaune, chaleur, blanc, carapace, reflets ennemis, traces, rouge et énergie.
INK, ARMOR, STEEL, VISOR, GOLD, FIRE, WHITE, SHELL, SHINE, DUST, RED, ARC = range(4, 16)


@dataclass(frozen=True)
class Scene:
    plot: int
    biome: int
    enemy: int
    weapon: int
    reverse: bool
    variant: int

    @property
    def palette(self):
        return BIOMES[self.biome][1] + (
            0x0C1422, 0x414951, 0x7F8F94, 0x90C8D6, 0xF5CE55, 0xE8844E, 0xFFF0C3,
            *ENEMIES[self.enemy][1], 0x9B7C70, 0xBC4651, 0x8CD5F1,
        )


class Raster:
    def __init__(self, base=None):
        self.pixels = bytearray(base) if base is not None else bytearray(WIDTH * HEIGHT)

    def rect(self, x, y, w, h, color):
        start, end = max(0, x), min(WIDTH, x+w)
        if start >= end:
            return
        stripe = bytes([color]) * (end-start)
        for row in range(max(y, 0), min(y+h, HEIGHT)):
            offset = row*WIDTH
            self.pixels[offset+start:offset+end] = stripe

    def disc(self, x, y, radius, color):
        for dy in range(-radius, radius+1):
            half = int((radius*radius-dy*dy)**0.5)
            self.rect(x-half, y+dy, 2*half+1, 1, color)

    def poly(self, points, color):
        edges = tuple(zip(points, points[1:]+points[:1]))
        for y in range(max(0, min(p[1] for p in points)), min(HEIGHT, max(p[1] for p in points))):
            intersections = sorted(
                a[0]+(y+0.5-a[1])*(b[0]-a[0])/(b[1]-a[1])
                for a, b in edges if min(a[1],b[1]) <= y+0.5 < max(a[1],b[1])
            )
            for left, right in zip(intersections[::2], intersections[1::2]):
                self.rect(round(left), y, round(right)-round(left), 1, color)

    def line(self, x, y, tx, ty, color, weight=1):
        steps = max(abs(tx-x), abs(ty-y), 1)
        if y == ty:
            self.rect(min(x,tx),y,abs(tx-x)+1,weight,color)
            return
        if x == tx:
            self.rect(x,min(y,ty),weight,abs(ty-y)+1,color)
            return
        for i in range(steps+1):
            self.rect(x+(tx-x)*i//steps,y+(ty-y)*i//steps,weight,weight,color)

    def packed(self, reverse=False):
        data = self.pixels
        if reverse:
            data = bytearray().join(data[i:i+WIDTH][::-1] for i in range(0,len(data),WIDTH))
        return bytes((a<<4)|b for a,b in zip(data[::2],data[1::2]))


def landscape(scene):
    rng = Random(400+19*scene.biome+scene.variant)
    pic = Raster()
    pic.rect(0,0,WIDTH,HEIGHT,0)
    pic.rect(0,16,WIDTH,27,1)
    pic.disc(158+rng.randrange(32),9,7+rng.randrange(4),2)
    for _ in range(18):
        x,y = rng.randrange(WIDTH),rng.randrange(13,28)
        pic.rect(x,y,rng.randrange(3,19),1,0 if scene.biome%2 else 2)
    ridges=[(x, rng.randrange(23,39)) for x in range(-8,WIDTH+20,12)]
    pic.poly(ridges+[(WIDTH,GROUND),(-8,GROUND)],3)
    if scene.biome in (3,7):
        for x in range(4,236,31):
            pic.poly([(x,42),(x+3,23),(x+8,26),(x+12,42)],2)
            pic.rect(x+3,29,4,13,3)
    pic.rect(0,GROUND,WIDTH,1,2)
    pic.rect(0,GROUND+1,WIDTH,HEIGHT-GROUND-1,3)
    for _ in range(33):
        x,y = rng.randrange(WIDTH),rng.randrange(GROUND+1,HEIGHT)
        pic.rect(x,y,rng.randrange(1,7),1,2)
    if scene.plot in (2,7,32):
        pic.poly([(116,43),(119,36),(125,31),(139,32),(143,43)],2)
        pic.poly([(127,43),(134,34),(139,32),(143,43)],3)
    return pic


def marine(pic, x, frame, weapon, *, facing=1, gait=0, lift=0, pose="walk", trim=GOLD):
    x = int(x)
    at = lambda offset: x + facing*offset
    feet = GROUND-lift
    if pose == "down":
        pic.poly([(at(-13),feet),(at(-10),feet-7),(at(8),feet-8),(at(16),feet-2),(at(15),feet)],INK)
        pic.line(at(-8),feet-5,at(8),feet-5,ARMOR,3)
        pic.line(at(-6),feet-3,at(2),feet-3,trim,2)
        pic.disc(at(12),feet-4,4,STEEL)
        pic.rect(min(at(13),at(16)),feet-5,3,2,VISOR)
        return
    step = (int(sin(frame*gait)*5) if gait else 1)
    head = feet-32+(abs(step)%3 if gait else 0)
    hip = head+20
    cape = -12-abs(step)//2
    pic.poly([(at(-4),head+10),(at(2),head+20),(at(cape),feet-3),(at(-7),feet-12)],INK)
    pic.line(at(-5),head+14,at(cape+1),feet-5,trim)
    for stride, color in ((-step-3, ARMOR),(step+4,STEEL)):
        knee = at(stride//2)
        pic.line(at(0),hip,knee,feet-8,INK,5)
        pic.line(knee,feet-8,at(stride),feet-3,color,3)
        pic.line(at(stride),feet-2,at(stride+4),feet-2,INK,2)
    pic.poly([(at(-6),head+10),(at(3),head+9),(at(8),head+13),(at(3),hip+2),
              (at(-5),hip+2),(at(-8),head+15)],INK)
    pic.line(at(-4),head+13,at(4),head+13,ARMOR,4)
    pic.line(at(-4),head+11,at(3),head+11,STEEL,2)
    pic.line(at(-4),hip,at(3),hip,trim)
    pic.disc(at(0),head+5,6,INK)
    pic.disc(at(1),head+4,5,ARMOR)
    pic.line(at(-2),head+1,at(3),head+1,STEEL,2)
    pic.line(at(-1),head,at(2),head,trim)
    pic.line(at(1),head+4,at(6),head+4,VISOR,2)
    if pose == "salute":
        pic.line(at(3),head+12,at(10),head+7,STEEL,3)
        pic.line(at(10),head+7,at(5),head+3,ARMOR,3)
        return
    gun_lengths = (16,13,17,15,12,22,19,15)
    gun_color=(STEEL,STEEL,ARC,VISOR,FIRE,ARMOR,STEEL,VISOR)[weapon]
    pic.line(at(3),head+13,at(11),head+16,STEEL,3)
    pic.line(at(7),head+13,at(7+gun_lengths[weapon]),head+13,INK,4)
    pic.line(at(8),head+13,at(6+gun_lengths[weapon]),head+13,gun_color,2)
    if weapon in (0,1,6):
        pic.line(at(11),head+16,at(10),head+20,INK,2)
    elif weapon in (2,3,7):
        pic.line(at(12),head+12,at(17),head+12,WHITE)
    else:
        pic.line(at(13),head+11,at(18),head+11,trim,2)


def opponent(pic, x, frame, enemy, *, down=False, jump=0):
    x, floor = int(x), GROUND-jump
    stride = int(sin(frame*0.9)*4)
    if down:
        pic.poly([(x-13,floor),(x-8,floor-7),(x+9,floor-8),(x+14,floor)],SHELL)
        pic.line(x-6,floor-6,x+8,floor-6,SHINE)
        return
    if enemy in (0, 1, 6, 8, 9):
        height, body, legs = {0:(17,23,3), 1:(23,31,3), 6:(19,25,4),
                              8:(25,19,3), 9:(30,42,4)}[enemy]
        for i in range(legs):
            joint = x-body//3+i*8
            foot = joint+(i-1)*7+stride*(-1 if i==1 else 1)
            pic.line(joint,floor-height+9,foot,floor-4,SHINE,2)
            pic.line(foot,floor-4,foot-5,floor-1,SHELL,2)
        pic.poly([(x-body//2-4,floor-height+10),(x-8,floor-height),
                  (x+body//2-3,floor-height-2),(x+body//2+5,floor-height+5),
                  (x+body//2,floor-height+13)],SHELL)
        pic.line(x-5,floor-height+1,x+body//2-3,floor-height-1,SHINE,2)
        pic.disc(x-9,floor-height+6,1,RED)
        if enemy==0:
            pic.line(x-9,floor-height+7,x-18,floor-height+11,SHINE,2)
        elif enemy in (1,9):
            for i in range(3 if enemy==1 else 5):
                px=x-body//2+5*i
                pic.poly([(px,floor-height+2),(px+3,floor-height-6),(px+8,floor-height+4)],SHINE)
            pic.line(x-body//2,floor-height+8,x-body//2-8,floor-height+16,STEEL,3)
        elif enemy==6:
            pic.disc(x+5,floor-height+3,9,SHINE)
            pic.disc(x+7,floor-height+1,4,WHITE)
            pic.line(x-10,floor-height+8,x-22,floor-height+8,SHINE,3)
        else:
            for dy in (1,7):
                claw=floor-height+dy+stride
                pic.line(x-5,floor-height+7,x-20,claw,SHINE,3)
                pic.line(x-20,claw,x-23,claw+4,SHINE,2)
    elif enemy in (2,3,11):
        height = 28+(enemy!=2)*5
        for foot in (x-4-stride,x+5+stride):
            pic.line(x,floor-11,foot,floor-2,INK,5)
            pic.line(foot,floor-8,foot,floor-2,SHINE,2)
        if enemy==3:
            pic.rect(x-13,floor-height+7,27,6,SHINE)
            pic.rect(x-14,floor-height+10,5,11,STEEL)
            pic.rect(x+10,floor-height+10,5,11,STEEL)
        pic.poly([(x-8,floor-height+7),(x+8,floor-height+7),
                  (x+5,floor-9),(x-4,floor-10)],SHELL)
        pic.rect(x-4,floor-height,8,7,INK)
        pic.line(x-4,floor-height+3,x+3,floor-height+3,RED,2)
        pic.line(x-14,floor-height+13,x-4,floor-height+13,SHINE,3)
        if enemy==11:
            y=floor-height+8
            pic.poly([(x-15,y),(x-5,y),(x-4,y+12),(x-10,y+19),(x-16,y+11)],STEEL)
            pic.line(x-14,y+3,x-12,y+13,ARC,2)
    elif enemy==10:
        y=floor-11
        pic.rect(x-20,y,39,10,INK)
        for wheel in range(x-15,x+19,7):
            pic.disc(wheel,y+5,3,STEEL)
        pic.poly([(x-22,y),(x-17,y-5),(x+14,y-5),(x+21,y)],SHELL)
        pic.rect(x-8,y-10,17,7,SHINE)
        pic.line(x-8,y-8,x-27,y-8,STEEL,3)
        pic.rect(x-14,y-3,4,2,RED)
    elif enemy==5:
        y=floor-30+stride//2
        for foot in (x-18,x,x+17):
            pic.line(x,y+5,(x+foot)//2,y+15,ARC,2)
            pic.line((x+foot)//2,y+15,foot,floor-2,SHINE,2)
        pic.poly([(x-12,y+1),(x-8,y-5),(x+8,y-5),(x+12,y+1),(x+7,y+6),(x-7,y+6)],SHELL)
        pic.disc(x,y,4,ARC)
        pic.disc(x,y,2,WHITE)
    elif enemy==7:
        y=floor-18-int(sin(frame*0.4)*6)
        tip=y+int(sin(frame*1.6)*11)
        pic.poly([(x-3,y),(x-27,tip-4),(x-20,tip+3),(x-10,y+6),(x,y+5)],SHELL)
        pic.poly([(x+3,y),(x+27,tip-4),(x+20,tip+3),(x+10,y+6),(x,y+5)],SHINE)
        pic.line(x-8,y,x+8,y,INK,3)
        pic.disc(x-6,y-1,2,RED)
        pic.line(x+3,y+3,x+12,y+8,SHELL)
    else:
        y = floor-18-int(sin(frame*0.36)*3)
        pic.poly([(x-17,y),(x-10,y-7),(x+9,y-7),(x+17,y),(x+9,y+6),(x-8,y+6)],SHELL)
        pic.line(x-12,y,x+12,y,SHINE,2)
        pic.disc(x,y+1,3,ARC)


def projectile(pic, start, end, y, weapon, frame):
    if end<start:
        start,end = end,start
    if weapon==3:
        points = [(start,y),(start+(end-start)//3,y+3),(start+(end-start)*2//3,y-3),(end,y)]
        for a,b in zip(points,points[1:]):
            pic.line(*a,*b,ARC,2)
    elif weapon==4:
        for i in range(5):
            pic.disc(min(end,start+4+i*5),y+int(sin(frame+i)*4),2+i%3,FIRE if i%2 else GOLD)
    elif weapon in (5,7):
        at = max(start,end-15+frame%3*7)
        pic.line(max(start,at-16),y,at,y,DUST,2)
        pic.disc(at,y,3,ARC if weapon==7 else FIRE)
    elif weapon==2:
        pic.line(start,y,end,y,ARC,2)
        pic.line(start,y+1,end,y+1,WHITE)
    else:
        for i in range(3 if weapon in (1,6) else 1):
            pic.line(start+i*13,y+i%2,min(end,start+i*13+23),y+i%2,GOLD)
        pic.disc(start,y,2,WHITE)


def burst(pic, x, y, age, *, sparks=False):
    if not 0<=age<8:
        return
    for i, (dx,dy) in enumerate(((-3,-1),(3,-1),(-1,-3),(1,-4),(4,-2),(-4,-2))):
        pic.rect(x+dx*(age+1)//2, y+dy*age//2+age*age//14,2+(i%2),2,DUST if sparks else RED)


def explosion(pic, x, frame, impact):
    age = frame-impact
    if not 0<=age<10:
        return
    for dx,dy,size in ((0,-5,9),(-10,0,5),(11,-1,6),(4,-11,5)):
        pic.disc(x+dx,y=GROUND+dy-min(age,6),radius=max(1,size+min(age,4)-max(0,age-4)),
                 color=FIRE if age<5 else DUST)
    if age<4:
        pic.disc(x,GROUND-7-age,7-age,WHITE)
    burst(pic,x,GROUND-9,age,sparks=True)


def pod(pic, x, frame, impact, supply=False):
    if impact-8<=frame<impact:
        y = GROUND-25+(frame-impact)*5
        pic.line(x,y-15,x,y,ARC,2)
    elif impact<=frame<impact+5:
        y = GROUND-13
    else:
        return
    pic.poly([(x-7,y),(x+7,y),(x+9,y+10),(x+4,y+15),(x-4,y+15),(x-9,y+10)],STEEL)
    pic.rect(x-5,y+2,10,3,GOLD if supply else ARC)
    pic.rect(x-3,y+8,6,5,INK)


def turret(pic, x, facing):
    pic.line(x-10,GROUND-1,x+10,GROUND-1,INK,2)
    pic.line(x,GROUND-2,x,GROUND-14,STEEL,4)
    pic.rect(x-7,GROUND-18,14,7,ARMOR)
    pic.line(x,GROUND-17,x+facing*16,GROUND-17,STEEL,3)
    pic.disc(x+facing*5,GROUND-15,2,RED)


def drone(pic, x, y):
    pic.poly([(x-13,y),(x-7,y-4),(x+7,y-4),(x+13,y),(x+5,y+5),(x-5,y+5)],STEEL)
    pic.line(x-4,y,x+4,y,ARC,2)


def fragments(pic, x, y, age, color, *, lift=6):
    if not 0<=age<11:
        return
    for i, velocity in enumerate((-5,-3,-1,1,3,5)):
        dx=velocity*(age+1)//2
        dy=age*(age-(lift+i%3))//4
        pic.rect(x+dx,y+dy,1+i%3,2-i%2,color if i%2 else SHINE)


def defeat(pic, x, f, hit, enemy, style):
    age=f-hit
    if age<0:
        opponent(pic,x,f,enemy)
    elif style=="launch":
        if age<8:
            opponent(pic,x+age*3,f,enemy,down=True,jump=max(0,age*(9-age)//2))
            burst(pic,x,GROUND-7,age,sparks=enemy in (2,3,10,11))
    elif style=="fragment":
        fragments(pic,x,GROUND-13,age,STEEL if enemy in (2,3,10,11) else FIRE)
    elif style=="plasma":
        if age<6:
            pic.disc(x,GROUND-19,9-age,ARC if age%2 else WHITE)
            pic.disc(x,GROUND-19,max(1,6-age),1)
        fragments(pic,x,GROUND-23,age,ARC,lift=11)
    elif style=="burn":
        offset=min(age,6)*3
        opponent(pic,x+offset,f,enemy,down=age>=6)
        for i in range(3):
            y=GROUND-8-(age*2+i*4)%19
            if age<10:
                pic.disc(x+offset-3+i*5,y,2+i%2,FIRE if (age+i)%2 else GOLD)
            if age<13:
                pic.disc(x+offset+i*3,y-9,1,DUST)
    elif style=="crush":
        pic.line(x-12,GROUND-1,x+13,GROUND-1,SHELL,2)
        fragments(pic,x,GROUND-4,age,RED,lift=4)
    elif style=="freeze":
        if age<4:
            pic.poly([(x-13,GROUND),(x-10,GROUND-21),(x+8,GROUND-25),(x+16,GROUND)],ARC)
            pic.line(x-7,GROUND-19,x+9,GROUND-3,WHITE,2)
        else:
            fragments(pic,x,GROUND-13,age-4,ARC,lift=9)
    else:
        opponent(pic,x,f,enemy,down=True)
        burst(pic,x,GROUND-10,age,sparks=enemy in (2,3,10,11))


def render_extra(pic, scene, f):
    plot, enemy = scene.plot, scene.enemy
    gun=FIXED_WEAPONS.get(plot,scene.weapon)
    x=158+(scene.variant%5-2)*7
    hit=18+scene.variant%3
    age=f-hit

    if plot==20:
        marine(pic,55+min(f,8),f,gun,pose="salute")
        pic.rect(x-7,GROUND-3,14,3,STEEL)
        pic.rect(x-2,GROUND-4,4,2,RED if f%2 else GOLD)
        defeat(pic,max(x,x+5*(hit-f)),f,hit,enemy,"launch")
        explosion(pic,x,f,hit)
    elif plot==21:
        marine(pic,90+min(f,9)*2,f,gun)
        defeat(pic,x,f,hit,enemy,"burn")
        if 11<=f<=hit:
            projectile(pic,118,x,31,4,f)
    elif plot==22:
        marine(pic,x-62,f,gun)
        defeat(pic,x,f,hit,enemy,"fragment")
        if f in (hit-4,hit-2,hit,hit+1):
            projectile(pic,x-42,x,23,3,f)
            pic.line(x,24,x+14,11,ARC)
        fragments(pic,x+6,21,age,GOLD,lift=8)
    elif plot==23:
        marine(pic,x-45,f,gun,pose="salute")
        defeat(pic,x,f,hit,enemy,"crush")
        pod(pic,x,f,hit,supply=True)
        if age>=0:
            pic.rect(x-10,GROUND-13,20,13,INK)
            pic.rect(x-8,GROUND-12,16,10,STEEL)
            pic.rect(x-7,GROUND-8,14,3,GOLD)
    elif plot==24:
        pic.rect(105,GROUND,86,5,0)
        if age<0:
            pic.line(105,GROUND-2,190,GROUND-2,STEEL,3)
            for beam in range(113,190,13):
                pic.line(beam,GROUND-1,beam+4,GROUND+3,STEEL)
        else:
            pic.line(105,GROUND-2,126,GROUND+age,STEEL,2)
            pic.line(190,GROUND-2,181,GROUND+age,STEEL,2)
            fragments(pic,x,GROUND,age,STEEL,lift=1)
        marine(pic,83,f,gun,pose="salute" if age>=0 else "walk")
        if age<8:
            opponent(pic,x,f,enemy,jump=-max(0,age*5))
    elif plot==25:
        marine(pic,x-78,f,gun,gait=0.6)
        defeat(pic,x,f,hit,enemy,"plasma")
        if hit-7<=f<hit:
            position=x-(hit-f)*7
            pic.line(position-13,22,position,22,ARC,2)
            pic.disc(position,22,4,VISOR)
            pic.disc(position,22,2,WHITE)
    elif plot==26:
        thrower=x-54
        marine(pic,thrower,f,gun,pose="down" if age>=0 else "salute")
        opponent(pic,x+16,f,enemy)
        if 5<=f<hit:
            phase=(f-5)/max(1,hit-5)
            px=thrower+round(51*sin(phase*3.14159))
            py=GROUND-5-round(20*abs(sin(phase*6.283)))
            pic.disc(px,py,2,GOLD)
        explosion(pic,thrower,f,hit)
        burst(pic,thrower,GROUND-9,age)
    elif plot==27:
        ally=x-54
        marine(pic,ally,f,gun,pose="down" if age>=0 else "walk")
        opponent(pic,x,f,enemy)
        if hit-6<=f<=hit+1:
            pic.line(ally+21,26,x-15,26,ARC,2)
            pic.line(x-15,26,ally+17,10,WHITE)
            pic.line(ally+17,10,ally,30,ARC,2)
            pic.disc(x-15,26,3,GOLD)
        burst(pic,ally,GROUND-8,age)
    elif plot==28:
        marine(pic,x-68,f,gun)
        defeat(pic,x,f,hit,enemy,"freeze")
        if hit-6<=f<hit:
            pic.disc(x-(hit-f)*6,31,3,ARC)
            for i in range(3):
                pic.rect(x-(hit-f)*6-i*5,29+i%2*4,2,1,WHITE)
    elif plot==29:
        start=x-max(12,(hit-f)*6)
        marine(pic,start,f,gun,gait=1,pose="salute")
        defeat(pic,x,f,hit,enemy,"fragment")
        if abs(age)<=2:
            pic.line(start+9,21,start+20,11,WHITE,2)
            pic.line(start+12,23,start+25,19,GOLD,2)
            pic.line(start+15,26,start+25,24,DUST)
    elif plot==30:
        marine(pic,x-58,f,gun,pose="salute")
        defeat(pic,x,f,hit,enemy,"crush")
        if 5<=f<hit+6:
            px=x+(hit-f)*7
            pic.disc(px,GROUND-11,11,DUST)
            pic.disc(px+3,GROUND-13,7,3)
            pic.line(px-4,GROUND-16,px+4,GROUND-8,STEEL,2)
    elif plot==31:
        marine(pic,x-46,f,gun,gait=0.6)
        defeat(pic,x,f,hit,enemy,"plasma")
        if -4<=age<=5:
            beam=x+age*4
            pic.rect(beam-3,0,9,GROUND,ARC)
            pic.rect(beam,0,3,GROUND,WHITE)
            if age>=0:
                pic.rect(beam-3,GROUND-2,9,3,FIRE)
    elif plot==32:
        marine(pic,x-65,f,gun,pose="down" if age>=0 else "walk")
        if 10<=f<hit:
            left=x-(f-10)*5
            pic.line(left,25,left+13,26,VISOR,1)
            pic.disc(left+2,24,1,RED)
        elif age>=0:
            opponent(pic,x-42,f,enemy)
        if age>=0:
            burst(pic,x-65,GROUND-9,age)
    elif plot==33:
        opponent(pic,x+22,f,enemy)
        if hit-7<=f<hit:
            px=x+12-(f-hit+7)*7
            pic.disc(px,28+(f-hit+7)**2//4,3,SHINE)
        if age>=0:
            pic.line(x-51,GROUND-1,x-21,GROUND-1,SHINE,2)
        marine(pic,x-46+min(f,hit)*2+(max(0,age)*2),f,gun,gait=1,
               pose="down" if age>=0 else "walk")
        fragments(pic,x-42,GROUND-4,age,SHINE,lift=5)
    elif plot==34:
        marine(pic,x-85,f,gun)
        if age<0:
            opponent(pic,x+(hit-f)*3,f,enemy,jump=5)
        elif age<9:
            opponent(pic,x+age*3,f,enemy,down=age>=6,jump=max(0,21-age*3))
            burst(pic,x,GROUND-27,age)
        if age in (-1,0):
            pic.line(x-62,24,x,16,GOLD,1)
    else:
        turret(pic,110,1)
        marine(pic,77,f,gun)
        defeat(pic,x+max(0,hit-f)*4,f,hit,enemy,"launch")
        if 8<=f<hit-4:
            pic.disc(113,20-f%4,2,DUST)
        if age in (-2,0):
            projectile(pic,96,x,28,5,f)
        explosion(pic,x,f,hit)

def render(scene, background, f):
    pic = Raster(background.pixels)
    plot, enemy, weapon = scene.plot, scene.enemy, scene.weapon
    bias = (scene.variant%5-2)*3
    x = 26+2*min(f,18)+bias
    foe = 211-3*min(f,20)
    hit = 19+scene.variant%3
    armed = FIXED_WEAPONS.get(plot,weapon)

    if plot==0:
        marine(pic,15+5*f,f,weapon,gait=0.8,pose="salute" if 13<=f<19 else "walk")
        marine(pic,144+2*f,f+2,(weapon+2)%8,gait=0.9,trim=ARC)
    elif plot==1:
        marine(pic,44+5*f,f,weapon,gait=1.5)
        for gap in (0,27,52):
            opponent(pic,9+4*f-gap,f+gap,enemy)
    elif plot==2:
        marine(pic,min(155,20+6*f),f,weapon,gait=0.8,pose="down" if f>=hit else "walk")
        if f>=12:
            opponent(pic,141,f,enemy,jump=max(0,9-3*abs(f-15)))
        burst(pic,146,GROUND-8,f-hit)
    elif plot in (3,4,7):
        marine(pic,x if plot!=7 or f<21 else x-5*(f-20),f,weapon,gait=0.6,
               pose="down" if plot==7 and f>=24 else "walk")
        opponent(pic,foe if plot!=7 else 158,f,enemy,down=plot!=7 and f>=hit)
        if f in (12,15,18,hit):
            projectile(pic,x+20,foe,24,weapon,f)
        if plot==7 and 20<=f<=23:
            pic.line(158,24,x+4-8*(f-20),27,GOLD,2)
        burst(pic,foe if plot!=7 else x-8,GROUND-12,f-(24 if plot==7 else hit),sparks=enemy in (2,3,10,11) and plot!=7)
    elif plot==5:
        lift=max(0,19-3*abs(f-16))
        marine(pic,20+6*f,f,weapon,gait=1.0,lift=lift)
        opponent(pic,203-5*f,f,0,jump=max(0,8-3*abs(f-21)))
    elif plot in (6,8,9):
        ally = 129+bias
        marine(pic,x-(14 if plot==8 and f>=hit else 0),f,armed,gait=0.5)
        marine(pic,ally,f,(weapon+1)%8,pose="down" if f>=hit else "salute",trim=ARC)
        opponent(pic,207-2*f,f,enemy)
        if plot==9 and hit-2<=f<hit+2:
            projectile(pic,x+18,ally,24,3,f)
            projectile(pic,ally,193,23,3,f)
        elif hit-2<=f<=hit:
            projectile(pic,x+18,ally,26,armed,f)
        if plot==8:
            explosion(pic,ally,f,hit)
        burst(pic,ally,GROUND-8,f-hit)
    elif plot in (10,11):
        ally=101+bias
        marine(pic,ally,f,weapon,pose="down" if f>=hit else "salute",trim=ARC)
        opponent(pic,209-2*f,f,enemy)
        if plot==10:
            turret(pic,146,1 if f<13 else -1)
        else:
            drone(pic,155-f,10+int(sin(f*0.4)*3))
        if f in (14,17,hit,hit+2):
            projectile(pic,ally,146,26 if plot==10 else 14,weapon,f)
        burst(pic,ally,GROUND-9,f-hit)
    elif plot in (12,13,14):
        aim=112+bias
        marine(pic,aim-1,f,weapon,pose="down" if f>=hit and plot!=14 else "salute")
        opponent(pic,aim+30 if plot==14 else 185-2*f,f,enemy,down=f>=hit and plot==14)
        target=aim+29 if plot==14 else aim
        if 9<=f<hit:
            pic.disc(target,GROUND,3,ARC)
        pod(pic,target,f,hit,supply=plot==14)
        if plot==13:
            pod(pic,aim+52,f,hit+4)
            if f>=hit+7:
                marine(pic,aim+56+(f-hit-7)*4,f,weapon,gait=1.1,trim=ARC)
        explosion(pic,target,f,hit)
        if plot!=14:
            burst(pic,aim,GROUND-7,f-hit)
    elif plot in (15,16,17):
        aim=132+bias
        marine(pic,aim-25,f,armed,pose="down" if f>=hit and plot==17 else "salute")
        opponent(pic,aim+39,f,enemy,down=f>=hit and plot!=17)
        if 9<=f<hit:
            pic.disc(aim,GROUND,2,RED)
            pic.line(aim,16,aim,GROUND,RED)
        if plot==15 and 8<=f<=20:
            px=13*f-70
            pic.poly([(px-18,10),(px-7,3),(px+9,8),(px+20,9),(px+8,12),(px-12,13)],STEEL)
        if plot==16 and hit-3<=f<hit+6:
            px=aim+(f-hit)*6
            pic.rect(px-2,0,6,GROUND,ARC)
            pic.rect(px,0,2,GROUND,WHITE)
        explosion(pic,aim+22 if plot==15 else aim,f,hit)
        if plot==17:
            explosion(pic,aim-24,f,hit+2)
            explosion(pic,aim+36,f,hit+5)
            burst(pic,aim-25,GROUND-8,f-hit)
    elif plot==18:
        drone(pic,142+2*f,20+int(sin(f*0.45)*3))
        opponent(pic,173+min(55,2*f),f,enemy)
        marine(pic,16+4*f,f,weapon,gait=0.8,pose="salute" if f>=23 else "walk")
    elif plot==19:
        flag=136+bias
        pic.line(flag,GROUND,flag,8,STEEL,2)
        pic.poly([(flag+2,8),(flag+24,9+f%3),(flag+21,16),(flag+2,14)],GOLD)
        marine(pic,flag-22,f,weapon,pose="salute" if f<20 else "down")
        opponent(pic,188-2*f,f,enemy)
        explosion(pic,flag-26,f,20)
    else:
        render_extra(pic,scene,f)
    return pic


def rgb565(value):
    return ((value>>19)<<11) | (((value>>10)&63)<<5) | ((value>>3)&31)


def png(path, width, height, rows):
    def chunk(kind,data):
        return struct.pack(">I",len(data))+kind+data+struct.pack(">I",zlib.crc32(kind+data))
    scanlines=b"".join(b"\0"+row for row in rows)
    path.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",width,height,8,2,0,0,0))+
                     chunk(b"IDAT",zlib.compress(scanlines))+chunk(b"IEND",b""))


def write_preview(path, samples):
    width=WIDTH*2+8
    rows=[]
    for i in range(0,len(samples),2):
        joined=[b"".join(sample[y]+b"\x12\x1a\x2c"*8 for sample in samples[i:i+2])[:width*3] for y in range(HEIGHT)]
        rows.extend(joined+[b"\x12\x1a\x2c"*width]*5)
    png(path,width,len(rows),rows)


def scene_order(rounds):
    # Espacer les scénarios, les silhouettes, les décors et les types d'action.
    groups = (
        (0,1,5,18,24,32,33), (2,29,30), (3,4,6,7,8,9,21,22,25,26,27,28,34),
        (10,11,35), (12,13,14,23), (15,16,17,19,20,31),
    )
    action={plot:group for group,plots in enumerate(groups) for plot in plots}

    def penalty(scene, trail):
        return (sum(1000 for p in trail[-10:] if p.plot==scene.plot)
                +sum(120 for p in trail[-2:] if p.enemy==scene.enemy)
                +sum(25 for p in trail[-2:] if p.biome==scene.biome)
                +sum(20 for p in trail[-2:] if action[p.plot]==action[scene.plot])
                +sum(3 for p in trail[-1:] if p.weapon==scene.weapon))

    rng=Random(2709)
    best=[]
    best_score=float("inf")
    for _ in range(32):
        order=[]
        for batch in rounds:
            pending=list(batch)
            while pending:
                rng.shuffle(pending)
                pick=min(pending,key=lambda s:penalty(s,order[-10:]))
                order.append(pick)
                pending.remove(pick)
        ring=order[-10:]+order
        score=sum(penalty(p,ring[i:i+10]) for i,p in enumerate(order))
        if score<best_score:
            best,best_score=order,score
    return best


def main():
    parser=argparse.ArgumentParser(description="Génère les animations originales du bandeau M’PAD.")
    parser.add_argument("output",type=Path)
    args=parser.parse_args()
    args.output.mkdir(parents=True,exist_ok=True)
    rounds=[]
    rng=Random(1701)
    for variant in range(VARIANTS):
        batch=[]
        for plot in range(len(PLOTS)):
            biome=(variant+plot*3+variant//3)%len(BIOMES)
            enemy=FIXED_ENEMIES.get(plot,(variant*5+plot*7)%len(ENEMIES))
            weapon=FIXED_WEAPONS.get(plot,(variant*3+plot)%len(WEAPONS))
            batch.append(Scene(plot,biome,enemy,weapon,bool(rng.randrange(2)),variant))
        rounds.append(batch)
    scenes=scene_order(rounds)
    binary=args.output/"helldiver.mpa"
    archive=args.output/f"MPAD-Bandeau-{len(scenes)}-scenes-v2.zip"
    samples={}
    manifest=[]
    with binary.open("wb") as target:
        target.write(struct.pack("<4s6H",b"MPB1",WIDTH,HEIGHT,FRAMES,INTERVAL,len(scenes),0))
        for index,scene in enumerate(scenes,1):
            palette=scene.palette
            target.write(struct.pack("<16H",*(rgb565(color) for color in palette)))
            background=landscape(scene)
            sample=scene.variant==3 and (scene.plot in (8,12,16) or scene.plot>=20)
            colors=[color.to_bytes(3,"big") for color in palette]
            for f in range(FRAMES):
                image=render(scene,background,f)
                target.write(image.packed(scene.reverse))
                if sample and f==(20 if scene.plot>=10 else 17):
                    pixels=image.pixels
                    samples[scene.plot]=[
                        b"".join(colors[c] for c in (row[::-1] if scene.reverse else row))
                        for y in range(HEIGHT) for row in (pixels[y*WIDTH:(y+1)*WIDTH],)
                    ]
            foe=ENEMIES[scene.enemy][0] if scene.plot not in PLOTS_WITHOUT_ENEMY else "Escouade"
            weapon=WEAPONS[FIXED_WEAPONS.get(scene.plot,scene.weapon)]
            manifest.append(f"{index:03d} — {PLOTS[scene.plot]} / {BIOMES[scene.biome][0]} / {foe} / {weapon}")
    preview=[samples[key] for key in sorted(samples)]
    if len(preview)%2:
        preview=preview[:-1]
    write_preview(args.output/"apercu-bandeau.png",preview)
    with ZipFile(archive,"w",compression=ZIP_DEFLATED,compresslevel=5) as pack:
        pack.write(binary,"animations/helldiver.mpa")
        pack.writestr("LIRE-MOI.txt","Copier le dossier animations à la racine de la microSD en conservant son contenu existant.\n"
                     f"Le fichier animations/helldiver.mpa contient {len(scenes)} scènes de 3,2 secondes.\n"
                     "Chaque scène utilise des dessins originaux en 240 × 48.\n\n"+ "\n".join(manifest)+"\n")
    print(f"{len(scenes)} scènes | {binary.stat().st_size} octets | {archive.stat().st_size} octets compressés")


if __name__=="__main__":
    main()
