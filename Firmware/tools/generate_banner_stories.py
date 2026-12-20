import argparse
from dataclasses import dataclass
from math import cos, sin
from pathlib import Path
from random import Random
import struct
from zipfile import ZipFile, ZIP_DEFLATED

import generate_banner as art
from generate_banner import ARC, ARMOR, DUST, FIRE, GOLD, INK, RED, SHELL, SHINE, STEEL, VISOR, WHITE

WIDTH, HEIGHT, INTERVAL = 320, 48, 90
GROUND = 43
SKINS = {
    "dunes": (0x4C292A, 0xA65F48, 0xD18A59, 0x512E36),
    "jungle": (0x102C31, 0x3E6559, 0x71916F, 0x263938),
    "ice": (0x22334D, 0x587C9C, 0xB1CED9, 0x3E546B),
    "lava": (0x321D35, 0x6B3948, 0xC7563C, 0x492830),
    "ruins": (0x202935, 0x566C73, 0x839591, 0x3A4147),
    "spore": (0x322843, 0x5E4E6F, 0x9477A1, 0x41384E),
    "moon": (0x13182A, 0x434961, 0x777D94, 0x343448),
    "fort": (0x1C2835, 0x3F5569, 0x789BA8, 0x2F3F4A),
    "beach": (0x194263, 0x368180, 0xB8AE77, 0x627569),
    "canyon": (0x422D43, 0x885B70, 0xAC817C, 0x583D54),
    "bridge": (0x081C35, 0x204968, 0x537D97, 0x24384A),
    "hangar": (0x141E31, 0x3B4D61, 0x648295, 0x28384B),
    "quarters": (0x221D33, 0x554264, 0x867197, 0x38334B),
    "orbit": (0x080D23, 0x171C43, 0x424B71, 0x2F3854),
    "earth": (0x091C41, 0x1D5382, 0x5CA195, 0x55A2CB),
    "hole": (0x080713, 0x36234C, 0x8957A0, 0x251A3B),
    "city": (0x252A4E, 0x566190, 0x879FBF, 0x34384F),
    "grass": (0x284359, 0x548087, 0x9FB97B, 0x3A5A50),
    "foundry": (0x221E2D, 0x69453C, 0xAB6F42, 0x392C33),
    "reef": (0x122C44, 0x296C79, 0x6EABAA, 0x304966),
    "comet": (0x091326, 0x263E62, 0x718BC9, 0x35476F),
    "mire": (0x232A30, 0x4C6453, 0x87A26B, 0x303C3D),
    "array": (0x282853, 0x4C588B, 0x827EB0, 0x36374E),
}
SHIP_INTERIORS = {"bridge","hangar","quarters"}
SPACE = {"orbit","earth","hole"}
KIT = 8

# Name | setting | frames | weapon | cast (role:start:end) | actions (effect:x:percent)
SCRIPT = """
Course dans les dunes|dunes|37|0|run:26:298,b0:-24:232,b1:-55:216|dust:178:52
Le Hellpod du distrait|ice|57|1|salutefall:165:165,b7:294:228|hellpod:165:61
Grenade de retour|ruins|54|1|throwfall:101:101,b3:279:236|bounce:101:62
Saluts devant la banniere|grass|42|0|salute:77:129,salute:242:190|flag:160:0
Calin entre deux vagues|beach|52|3|hug:58:153,hug:263:168|heart:160:58
Cinq cents kilos pour une puce|canyon|79|5|retreat:98:32,b0:201:207|eagle500:208:60
Tout le trajet en rampant|spore|62|6|crawl:16:301|spores:140:25
L'araignee et son venin|jungle|62|4|spider:242:138|venom:129:52
Poignee de main puis avion|dunes|61|0|handplane:42:147,handplane:277:171|spark:160:40
Les deux avis sur le globe|bridge|64|0|watch:88:106,watch:240:208|globe:160:0,vote:160:61
Le destroyer depuis la falaise|canyon|54|0|watch:57:80|ship:195:0
Pause privee sur le vaisseau|quarters|55|0|peek:26:176,watch:305:239|private:179:49
Premier lever de Super Terre|earth|62|0||earth:178:0,ship:75:20
La flotte face au trou noir|hole|74|0||blackhole:197:0,ship:58:0
Le Pelican et son retardataire|ruins|76|6|run:10:180,b2:285:244|pelican:190:45,dust:195:51
Deploiement de deux pods|moon|62|0|watch:45:60,b1:266:222|hellpod:147:43,hellpod:205:68
Le colis trop lourd|fort|56|1|lift:55:136|supply:134:29,sweat:136:60
Tour de garde des automates|city|49|0|b2:305:89,b3:340:168,b11:369:246|
Bal des soucoupes|orbit|53|0|b4:28:225,b4:290:106,b7:200:134|scan:172:34
Une nurserie de Terminides|jungle|63|0|b0:18:119,b0:64:151,b6:302:221|eggs:166:48
A la queue leu leu|spore|52|0|b1:-22:82,b8:-72:141,b9:-120:205|
Char et blindage|fort|53|5|kneel:77:78,b10:300:213|rail:220:53
Le marcheur prend la foudre|ice|58|3|kneel:67:76,b5:267:194|chain:195:51
Cible reperdue dans la fumee|ruins|64|1|peek:60:109,b8:288:162|smoke:173:32,flash:174:68
Tir de couverture au sol|dunes|48|6|crawl:39:101,back:139:98,b2:298:241|machine:232:33
La tourelle se trompe de cote|hangar|60|6|salutefall:84:84,b2:300:233|sentry:168:30,crossfire:87:60
Le drone suit son ombre|city|62|7|watch:115:147,b4:302:228|guard:173:28
Le grand drapeau sous le napalm|lava|67|4|kneel:121:140,b6:288:218|flag:157:0,napalm:246:54
Recul de roquette dans un ravin|canyon|53|5|jumpfall:116:82,b3:281:228|rocket:227:48,crack:85:51
La carapace renvoie le rayon|moon|48|2|salutefall:73:74,b11:255:222|ricochet:217:54
Attaque en triangle|grass|46|1|kneel:43:82,kneel:140:112,b8:281:178|shotgun:184:48
Un char dans un trou de taupe|dunes|62|7|salute:65:64,b10:311:170|crack:171:58,crush:181:66
Le colosse ressort du brouillard|spore|58|0|back:109:62,b9:328:177|smoke:217:15,marker:188:60
Deux Helldivers et un seul bouclier|fort|56|2|hug:49:147,hug:231:164,b11:319:262|shield:156:53
Un seul tir contre un volant|beach|50|0|kneel:54:66,flyfall:286:199|sniper:200:58
De la lave sur le pantalon|lava|49|0|jumpfall:61:235|heat:130:33,flame:201:59
Marche arriere sur la glace|ice|57|1|slidefall:85:248,b1:312:207|ice:171:50
Pierres et artillerie|canyon|62|6|crawl:45:130,b9:297:233|barrage:222:58
Eagle et rebond de caisse|ruins|63|6|retreat:104:35,b10:297:233|eagle:225:42,supplybounce:189:67
Le laser trace une autoroute|dunes|60|2|salute:45:57,b1:255:168|orbital:179:57
Un essaim sur le quai|city|54|7|run:78:302,b7:0:191,b0:-40:208,b8:-65:237|alarm:155:30
Le chat et la souris|ruins|64|1|peek:31:96,b8:279:180|decoy:150:57
Mission lave sur le globe|bridge|59|0|watch:75:108,watch:231:209|globe:160:0,firevote:160:53
Un rendez-vous avec la planete glacee|orbit|70|0||iceplanet:235:0,ship:79:0
Le trou noir gobe un chasseur|hole|71|0||blackhole:218:0,swallow:212:45
Le destroyer passe de nuit|moon|60|0|watch:87:98,watch:280:246|ship:156:0
Un hublot et un anneau|quarters|56|0|sit:81:106|window:209:0
Beaucoup trop de bagages|hangar|63|0|lift:45:149,watch:243:198|luggage:159:47,pelican:224:60
Embarquement sous les tirs|beach|66|0|run:9:166,run:43:185,b3:296:236|pelican:181:42,machine:240:60
Pelican, un train bloque|hangar|63|0|watch:72:105|brokenpelican:208:56
Le champ de mines et l'araignee|grass|61|4|spider:290:192,retreat:109:60|mine:194:58
L'araignee garde son cocon|spore|66|0|spider:284:145,b0:51:111|eggs:199:15,venom:104:63
Acide contre roquettes|jungle|54|5|kneel:66:79,b6:290:205|rocket:211:44,venom:113:63
Gele puis brise|ice|60|3|kneel:58:72,b9:283:206|cryo:204:44,fracture:204:70
Un robot perd une chenille|fort|57|3|kneel:73:84,b10:293:213|chain:208:53,fragments:215:68
La boule de plasma avale tout|city|60|7|kneel:69:81,b4:296:205|plasma:198:60
Le canon lourd eclabousse|lava|54|5|kneel:58:77,b6:277:190|rocket:194:45,venom:187:67
Un char tourne sur lui-meme|ruins|62|2|b10:32:151,b2:293:201|ricochet:166:61
Le voyage des trois marcheurs|moon|63|0|b5:333:218,b5:278:148,b4:200:83|scan:171:50
Le lit de spores se reveille|spore|57|0|b0:66:113,b6:298:203|spores:154:18,eggs:160:60
La patrouille se scinde|grass|51|6|run:124:14,run:159:304,b1:223:152|dust:145:48
L'envoi orbital s'arrete juste devant|dunes|60|2|salute:65:93,b8:304:214|orbital:198:67
Le relais de munitions|fort|59|6|run:28:151,crawl:255:169|supply:159:41,pass:159:64
Le marathon de salut|beach|43|0|salute:28:93,salute:144:150,salute:294:219|flag:160:0
Tope-la apres la victoire|city|46|0|handplane:49:147,hug:265:167|spark:158:56
Le vrai plongeon dans la boue|jungle|50|1|jumpfall:32:244,b0:278:251|dust:191:62
Une caisse en guise de banc|hangar|55|0|sit:28:141,sit:291:175|supply:158:26
De mauvais coequipiers|ruins|54|1|salutefall:80:79,throwfall:240:240,b1:174:172|crossfire:159:58,boom:229:69
La recharge de trop|city|52|6|kneel:51:70,b7:290:216|jam:82:42,shotgun:224:71
Vol au-dessus de la grenade|dunes|49|0|jump:21:291,b0:256:201|bounce:185:63
Stratageme lance a l'envers|canyon|61|0|throwfall:112:112,b3:288:213|marker:110:30,barrage:113:67
Je voulais juste le ravitaillement|lava|58|4|retreat:157:70,b6:282:238|supply:162:50,napalm:194:68
Le leurre fait peur a son poseur|spore|54|0|retreat:125:15,b8:306:211|decoy:145:38,flash:145:63
La sonde frappe au mauvais endroit|fort|60|7|salutefall:130:130,b4:280:217|scan:130:35,emp:131:65
Foudre pendant le calin|grass|51|3|hug:39:152,hug:283:169|heart:161:51,chain:166:69
Un volcan traverse l'ecran|lava|62|0|crawl:7:300,b7:286:196|heat:170:30,barrage:241:63
Le pont tombe avant le marcheur|ice|56|2|watch:83:98,b5:300:168|crack:181:59,cryo:193:71
En route pour Super Terre|earth|61|0||earth:112:0,pelican:220:55
Satellites a contre-sens|orbit|57|0||iceplanet:80:0,satellite:185:20,swallow:249:59
Trou noir et debordement|hole|72|0|b4:37:213,b4:299:213|blackhole:213:0,emp:213:71
Vol de reconnaissance|beach|56|0|watch:82:106,b7:256:233|eagle:169:50,flag:131:0
Les rampants en duo|moon|55|4|crawl:12:268,crawl:38:290,b9:325:267|dust:207:55
L'araignee se fait ecraser|canyon|63|0|watch:45:67,spider:278:198|hellpod:207:62,crush:206:66
Le Terminide prend un canon a glace|ice|55|2|kneel:59:71,b6:268:196|cryo:193:50,fracture:193:64
Des spores dans la cantine|quarters|51|0|sit:90:95,retreat:221:302|spores:157:34,private:158:67
La poignee passe pour une cible|ruins|56|3|handplane:29:148,handplane:297:170,b11:324:267|spark:160:45,crossfire:161:70
La navette passe trop bas|beach|59|0|crawl:18:271,slidefall:110:228|pelican:193:39,dust:181:54
Le depart du train de mines|city|61|1|run:139:300,b8:21:194|mine:107:39,mine:163:55,mine:216:71
Un sac a dos mal branche|hangar|53|2|ejected:150:150,b2:273:250|jet:149:48,emp:150:72
La dispute sur le tableau des missions|bridge|61|0|dance:90:102,dance:249:220|globe:160:0,vote:160:41,firevote:160:65
Le bleu regarde le destroyer passer|grass|54|0|kneel:58:72,b0:308:231|ship:184:0,flag:97:0
Reprise du drapeau|fort|57|6|run:24:132,retreat:194:151,b3:321:242|flag:171:22,machine:241:62
Le tir part au mauvais moment|jungle|49|1|kneel:65:76,salutefall:189:189,b1:286:238|shotgun:189:51
Le Pelican s'en va sans la caisse|dunes|69|0|lift:44:165|supply:161:34,pelican:218:55
La bombe trop ambitieuse|moon|75|5|retreat:142:37,b0:197:204|eagle500:181:64,crack:175:72
Un motel pour deux|quarters|58|0|hug:32:151,hug:288:168|heart:159:60,window:229:0
Le drone indique la cantine|hangar|50|0|dance:43:116,dance:269:218|guard:160:45,luggage:178:59
La mare de venin grandit|spore|58|4|back:117:52,spider:319:197,b6:283:232|venom:130:50,heat:142:66
Premier contact avec l'Illuminate|orbit|61|0|b4:304:206,b5:18:125|scan:159:35,plasma:185:68
Embarquement pour Super Terre|earth|76|0||earth:187:0,ship:64:0,swallow:165:62
"""

EXTRA_SCRIPT = """
Un ver sous la ligne de mines|mire|70|1|worm:270:166,retreat:112:53|mine:183:59,quake:184:67
Peligro sur le tapis roulant|foundry|64|6|crawl:23:281,b2:307:238|conveyor:152:0,press:213:65
Brouillard de la maree et evacuation|reef|68|4|run:21:176,b6:298:241|tide:171:0,pelican:186:47
Le char heurte une parabole|array|66|5|b10:300:171,watch:75:113|dish:181:0,quake:188:67
Un convoi suit la queue d'une comete|comet|64|0||comet:205:0,ship:63:0,satellite:264:58
Le lance-filet attrape un volant|reef|53|0|flyfall:297:182,kneel:60:81|net:184:56
La fausse victoire du jetpack|foundry|58|2|ejected:126:163,watch:271:236|jet:145:42,press:167:74
Un salut pour un distributeur|hangar|52|0|salute:43:141|vend:172:58
Grosse araignee contre toile collante|mire|61|4|spider:276:192,crawl:17:146|venom:132:40,net:190:66
Derive de tourelle en apesanteur|comet|63|6|b4:306:202|floatgun:159:30,emp:208:71
Echange de drapeaux en territoire neutre|grass|57|0|handplane:37:143,handplane:283:174|flag:108:14,flag:218:37,pass:160:55
Pyramide de colis en plein repli|ruins|67|1|run:12:275,back:224:171,b8:309:239|stack:151:22,supplybounce:189:68
Un insecte pique la fusee eclairante|reef|54|5|b7:307:206,kneel:61:77|flare:193:50,gust:190:72
Bogue des portes du vaisseau|quarters|55|0|jumpfall:70:160,watch:260:220|airlock:173:65
Une livraison derriere la porte blindee|fort|62|7|watch:52:93,b11:303:230|airlock:149:36,supply:211:69
La parabole annonce le diner|array|62|0|b7:315:201,b4:32:133|dish:159:0,scan:165:49,morsel:166:62
Les autochtones sortent au reflux|reef|63|0|worm:316:195,b0:10:100,spider:302:229|tide:162:0,venom:195:60
Trois rayons et un seul bouclier|array|64|2|kneel:52:62,b11:248:195,b5:313:265|shield:200:33,reflector:200:62
Saut de fosses en cadence|mire|52|1|jump:10:286,jump:41:309|gap:106:0,dust:164:52,gap:225:0
Le nid se referme sur l'eclaireur|spore|62|0|crawl:39:159,b0:313:246|eggs:205:19,sporetrap:157:69
Le Pelican depose une caisse sur le mauvais quai|reef|76|0|lift:38:139,watch:270:213|pelican:219:39,stack:224:64,tide:158:0
Capture du char par aimant|foundry|66|3|b10:295:192,watch:67:109|magnet:196:49,fragments:194:76
Une escouade emporte le mauvais drapeau|grass|61|0|run:52:250,run:11:212,b8:302:258|decoy:168:36,flag:269:57
Petit compagnon dans un gros blindage|fort|55|0|b10:280:172,b0:232:132|hatch:174:55
C'est la faute du vent|dunes|64|5|salutefall:136:136,b1:295:232|flare:136:38,gust:139:56,hellpod:136:63
La rouille rattrape le marcheur|reef|63|3|b5:296:170,back:125:64|tide:149:0,chain:174:62,fracture:173:72
Pique-nique interrompu dans le sable|beach|57|1|sit:76:91,sit:221:178,worm:285:170|morsel:151:23,quake:152:63
Chasseur contre liaison satellite|array|59|0|flyfall:313:191,kneel:52:66|dish:204:0,rail:193:59
Averse d'eclats autour du destroyer|comet|69|7||ship:155:0,comet:221:24,fragstorm:166:64
Le ver saute la barriere|mire|62|4|worm:288:142,run:77:231|gap:147:0,flame:161:54
Couverture au canon electro-aimante|foundry|58|3|kneel:59:77,b3:308:218|magnet:221:36,chain:220:64
Une course qui finit dans le sas|hangar|59|0|run:18:259,b8:-22:213|airlock:224:62,alarm:235:42
Scan de securite du garde-nappe|quarters|61|0|peek:53:123,watch:277:237|window:209:0,vend:159:47,alarm:159:70
Ramenes au port par le meme drone|reef|63|2|slidefall:63:145,slidefall:307:226|tide:164:0,guard:175:44,net:181:58
Le char reste coince au peage|ruins|60|7|b10:262:169,b2:275:228,watch:82:102|airlock:169:53,hatch:171:68
Canon orbital sur un pont meteo|array|70|2|retreat:113:38,b9:305:233|dish:181:0,orbital:228:67
Le gros Terminide couvre les petits|jungle|55|1|b9:280:222,b0:264:192,b0:293:241,kneel:76:81|shotgun:212:55,shield:211:62
Balles en cloche a la fonderie|foundry|56|1|jumpfall:61:138,b11:308:223|ricochet:203:48,magnet:162:65
Le bazar des caisses de munitions|fort|65|6|lift:36:119,lift:293:195|stack:154:32,conveyor:159:0,supplybounce:165:63
Comete devant la Super Terre|earth|72|0||earth:190:0,comet:83:35,satellite:243:61
Le remorqueur perd sa prise|orbit|65|0||ship:111:0,magnet:171:41,swallow:258:68
Maree haute sur le drapeau|reef|60|0|watch:76:114,b6:290:227|flag:162:13,tide:175:0,morsel:190:64
Trois pods et une panne de courant|city|78|0|crawl:36:193,b4:311:224|hellpod:146:44,hellpod:186:56,hellpod:228:67,emp:207:71
Un pas de danse evite le rayon|array|58|2|dance:116:172,b4:310:214|reflector:188:58,flare:154:68
Des automates alignes au distributeur|foundry|59|0|b2:302:256,b3:258:224,b11:217:193|vend:175:57
Une araignee poursuit deux amis|mire|63|5|run:72:302,run:44:265,spider:-19:218|venom:234:59
Laser d'atterrissage et char en fuite|fort|68|2|b10:52:231,kneel:103:87|pelican:210:32,orbital:214:62
Colis d'urgence dans le cratere|moon|59|4|jump:31:151,b1:306:234|gap:162:0,supply:176:49,press:211:64
La sonde scientifique chasse une bulle|comet|62|7|b4:300:228|satellite:186:23,scan:197:40,net:229:68
Le dernier salut avant le decollage|hangar|74|0|salute:41:89,salute:113:137,run:235:310|pelican:199:42,flare:171:68
"""


@dataclass(frozen=True)
class Cue:
    name: str
    x: int
    at: int


@dataclass(frozen=True)
class Scene:
    name: str
    setting: str
    frames: int
    weapon: int
    cast: tuple
    cues: tuple


def stories():
    def parse(track):
        result = []
        for cue in filter(None, track.split(",")):
            role, x, at = cue.split(":")
            result.append(Cue(role, int(x), int(at)))
        return tuple(result)

    def read(script):
        entries=[]
        for line in script.strip().splitlines():
            name, setting, frames, weapon, cast, cues = line.split("|")
            entries.append(Scene(name, setting, int(frames), int(weapon), parse(cast), parse(cues)))
        return entries

    original=read(SCRIPT)
    extra=read(EXTRA_SCRIPT)
    assert len(original)==100 and len(extra)==50
    assert len({scene.name for scene in original+extra})==150
    # Keep the original hundred scenes in their existing order and with the same art seeds.
    Random(281).shuffle(original)
    Random(713).shuffle(extra)
    return original+extra


def terrain(scene, index):
    image = art.Raster()
    rng = Random(index*79+41)
    image.rect(0, 0, WIDTH, HEIGHT, 0)
    if scene.setting in SPACE:
        for i in range(35):
            image.rect(rng.randrange(WIDTH), rng.randrange(HEIGHT), 1+(i%3==0), 1, (1,2,STEEL)[i%3])
        return image
    if scene.setting in SHIP_INTERIORS:
        image.rect(0,34,WIDTH,14,3)
        image.line(0,37,319,37,2)
        image.line(0,43,319,43,1,2)
        for x in range(3,WIDTH,48):
            image.poly([(x,0),(x+8,0),(x+11,34),(x+4,34)],1)
            image.line(x+10,7,x+40,7,2)
            image.rect(x+11,8,7,1,GOLD if scene.setting=="hangar" else ARC)
            image.line(x-6,43,x+4,48,1)
        if scene.setting=="bridge":
            image.rect(18,30,61,6,1)
            image.rect(248,30,52,6,1)
            image.rect(19,31,34,1,ARC)
        elif scene.setting=="quarters":
            image.rect(21,27,42,12,1)
            image.rect(24,28,30,4,2)
            image.rect(271,14,38,27,1)
        else:
            image.line(0,2,319,2,2,2)
            for x in range(8,WIDTH,43):
                image.line(x,46,x+14,46,GOLD)
        return image

    image.rect(0,13,WIDTH,30,1)
    image.disc(rng.randrange(29,291),rng.randrange(6,16),rng.randrange(5,12),2)
    if scene.setting in ("ruins","fort","city"):
        for x in range(-10,WIDTH,19):
            high=rng.randrange(16,33)
            image.rect(x,high,14+rng.randrange(7),43-high,3)
            if high<25:
                image.rect(x+2,high+3,4,2,2)
            if scene.setting=="fort":
                image.line(x,high,x+18,high,2,2)
    elif scene.setting=="beach":
        for i in range(6):
            y=21+i*3
            x=rng.randrange(4,33)
            image.line(x,y,319-x,y,2,1)
        image.poly([(0,41),(62,37),(110,40),(188,34),(270,39),(319,38),(319,46),(0,46)],3)
    else:
        points=[(x,rng.randrange(20 if scene.setting=="canyon" else 24,40)) for x in range(-7,WIDTH+20,12)]
        image.poly(points+[(WIDTH,43),(-7,43)],3)
        for x in range(6,WIDTH,17):
            y=rng.randrange(17,35)
            image.line(x,y,x+rng.randrange(4,18),y,1,1)
            if scene.setting in ("jungle","spore","grass"):
                image.line(x,y+5,x-3,42,2,1)
                image.rect(x-7,y+6,10,1,2)
            if scene.setting=="ice":
                image.poly([(x,42),(x+2,31),(x+7,42)],2)
    if scene.setting in ("foundry","reef","comet","mire","array"):
        for x in range(13,WIDTH,37):
            if scene.setting=="foundry":
                image.rect(x,10,5,33,INK)
                image.rect(x,10,34,4,STEEL)
                image.line(x+3,18,x+29,18,3,2)
                image.disc(x+24,15,2,FIRE)
            elif scene.setting=="reef":
                image.poly([(x-7,43),(x-4,33),(x+2,29),(x+9,43)],2)
                image.line(x-2,37,x+3,31,ARC)
            elif scene.setting=="comet":
                image.disc(x,9+rng.randrange(16),1,WHITE)
                image.line(x,37,x+5,35,STEEL,1)
            elif scene.setting=="mire":
                image.line(x-6,43,x+13,43,SHINE)
                image.line(x+5,26,x,43,INK,2)
                image.disc(x+5,24,2,2)
            else:
                image.line(x,43,x+2,24,INK,2)
                image.line(x-8,25,x+10,25,STEEL,2)
                image.rect(x+2,19,3,4,ARC)
    image.rect(0,43,WIDTH,1,2)
    image.rect(0,44,WIDTH,4,3)
    for _ in range(36):
        image.rect(rng.randrange(WIDTH),rng.randrange(44,HEIGHT),rng.randrange(1,7),1,2)
    return image


def craft(pic,x,y,kind,tilt=0):
    if kind=="ship":
        pic.poly([(x-48,y-1),(x-34,y-8),(x+28,y-7),(x+47,y),(x+23,y+5),(x-37,y+4)],STEEL)
        pic.rect(x-27,y-11,28,4,ARMOR)
        pic.line(x-34,y+2,x+19,y+2,INK,2)
        pic.line(x-45,y-1,x-33,y-1,ARC,2)
        pic.line(x+7,y-4,x+29,y-4,GOLD)
    elif kind=="eagle":
        pic.poly([(x-28,y+3),(x-6,y-2),(x-1,y-9),(x+8,y-5),(x+24,y+1),(x+12,y+4),(x-17,y+5)],STEEL)
        pic.line(x-29,y+2,x-34,y+3,FIRE,2)
        pic.line(x+4,y-2,x+13,y,ARC)
    else:
        pic.poly([(x-29,y+5),(x-19,y-5),(x+13,y-8),(x+27,y-1),(x+24,y+6),(x-16,y+9)],STEEL)
        pic.line(x-28,y+4,x+25,y+4,INK,2)
        pic.rect(x+9,y-4,9,4,ARC)
        for engine in (-17,16):
            pic.rect(x+engine-4,y+6,8,4,ARMOR)
            pic.poly([(x+engine-3,y+10),(x+engine+4,y+10),(x+engine+tilt,y+17)],FIRE)
        pic.line(x-13,y+8,x-18,y+13,STEEL,2)
        pic.line(x+10,y+8,x+13,y+14,STEEL,2)


def globe(pic,x,y,frame,kind):
    radius=13 if kind=="globe" else 20
    pic.disc(x,y,radius+2,INK)
    pic.disc(x,y,radius,ARC if kind=="iceplanet" else 1)
    shifted=frame%9-4
    if kind=="iceplanet":
        pic.line(x-25,y+6,x+25,y-3,WHITE,2)
        pic.line(x-23,y+9,x+27,y,STEEL)
    elif kind=="earth":
        pic.poly([(x-14+shifted,y-10),(x-6+shifted,y-13),(x+4+shifted,y-9),
                  (x+2+shifted,y-1),(x-4+shifted,y+2),(x-7+shifted,y+9)],2)
        pic.poly([(x+2,y+7),(x+12,y+2),(x+17,y+7),(x+9,y+15)],3)
        pic.line(x-15,y-4,x-5,y-4,WHITE)
        pic.line(x+1,y+13,x+11,y+12,WHITE)
    else:
        pic.line(x-radius,y,x+radius,y,ARC)
        pic.line(x,y-radius,x,y+radius,ARC)
        for side in (-1,1):
            pic.line(x,y-radius,x+side*7,y,2)
            pic.line(x+side*7,y,x,y+radius,2)
        pic.rect(x-5+shifted,y-4,3,3,GOLD)
        pic.rect(x+5,y+5,2,2,RED)
        pic.rect(x-7,y+radius+2,15,3,STEEL)


def spider(pic, x, f, frame, down=False):
    if down:
        art.defeat(pic,x,f,frame,9,"crush")
        return
    step=round(sin(f*0.55)*5)
    body=24+step//3
    for i, spread in enumerate((-33,-22,-9,15,27,39)):
        joint=x+spread//2
        knee=16+abs(spread)//6+(step if i%2 else -step)//2
        pic.line(x+spread//5,body+3,joint,knee,SHINE,2)
        pic.line(joint,knee,x+spread+(step if i%2 else -step),42,SHELL,3)
    pic.disc(x+5,body,11,INK)
    pic.disc(x+7,body-2,9,SHELL)
    pic.line(x+3,body-8,x+11,body-8,SHINE,2)
    pic.disc(x-7,body+4,6,SHELL)
    pic.rect(x-12,body+3,4,2,RED)
    pic.line(x-9,body+8,x-17,body+11,SHINE,2)


def actor(pic, cue, scene, frame, strike):
    phase=frame / max(1,scene.frames-1)
    role=cue.name
    x=round(cue.x+(cue.at-cue.x)*phase)
    face=-1 if cue.at<cue.x else 1
    if role in ("hug","handplane"):
        approach=min(1,phase/0.53)
        x=round(cue.x+(cue.at-cue.x)*approach)
    if role=="peek" and scene.name=="Pause privee sur le vaisseau":
        if phase>=0.49:
            return
        x=round(cue.x+(cue.at-cue.x)*min(1,phase/0.49))
    weapon=scene.weapon
    if role.startswith("b") and role[1:].isdigit():
        enemy=int(role[1:])
        if strike:
            style,location,hit = strike
            art.defeat(pic, min(max(x, location-12), location+12), frame, hit, enemy, style)
        else:
            art.opponent(pic,x,frame,enemy)
        return
    if role=="worm":
        if strike:
            style,location,hit=strike
            art.defeat(pic,location,frame,hit,9,style)
        else:
            height=8+round(10*abs(sin(frame*.15)))
            for i in range(6):
                px=x+i*8
                y=42-round(height*abs(sin(i*.6+frame*.16)))
                pic.disc(px,y,7,SHELL)
                pic.line(px-3,y-4,px+2,y-4,SHINE,2)
                if i==0:
                    pic.line(px-6,y-2,px-2,y-2,RED,2)
                    pic.poly([(px-7,y),(px-13,y-4),(px-9,y+3)],SHINE)
        return
    if role=="spider":
        spider(pic,x,frame,strike[2] if strike else 0,bool(strike))
        return
    if role=="flyfall":
        if phase<0.58:
            art.opponent(pic,x,frame,7,jump=6)
        elif phase<0.83:
            art.opponent(pic,x+round((phase-0.58)*58),frame,7,jump=-round((phase-0.58)*60))
        else:
            art.opponent(pic,x+15,frame,7,down=True)
        return
    if role=="crawl":
        stride=round(sin(frame*0.85)*4)
        head=x+face*13
        pic.line(x-10,38,head-3,38,INK,5)
        pic.line(x-8,37,head-5,37,STEEL,2)
        pic.line(x-9,40,x-face*(17+stride),42,ARMOR,2)
        pic.line(head-5,40,head+face*(4+stride),42,STEEL,2)
        pic.disc(head,36,4,ARMOR)
        pic.line(head,35,head+face*3,35,VISOR)
        pic.line(head+face*2,38,head+face*14,38,INK,2)
        return

    falls={"salutefall":0.62,"throwfall":0.61,"jumpfall":0.64,"slidefall":0.65}
    pose="down" if phase>=falls.get(role,2) else "walk"
    lift=0
    gait=0.76 if role in ("run","retreat","back","jump","jumpfall","dance") else 0
    if role in ("jump","jumpfall","ejected") and pose!="down":
        lift=max(0,round((0.23-abs(phase-0.53))*(90 if role=="ejected" else 54)))
    if role=="dance":
        lift=max(0,round(sin(frame*0.51)*5))
    if role=="kneel" or role=="sit":
        # Bassin plus bas, pieds encore posés.
        art.marine(pic,x,frame,weapon,facing=face,gait=0,pose="down" if role=="sit" else "walk")
        if role=="sit":
            pic.rect(x-7,33,12,8,ARMOR)
            pic.disc(x-2,29,5,ARMOR)
            pic.line(x-1,28,x+2,28,VISOR)
        return
    social=role in ("hug","handplane","watch","peek","lift","plane")
    if (role in ("salute","salutefall","throwfall") or social) and pose!="down":
        pose="salute"
    if role in ("hug","handplane") and 0.39<=phase<=0.76:
        face=1 if cue.x<160 else -1
    if role=="handplane" and phase>0.63:
        lift=max(0,round(sin((phase-0.63)*9)*5))
        x-=round((phase-0.63)*145)*face
    art.marine(pic,x,frame,weapon,facing=face,gait=gait,lift=lift,pose=pose,
               trim=ARC if cue.x>160 else GOLD)
    if role=="hug" and phase>0.48:
        pic.line(x,23,x+face*13,25,STEEL,3)
    elif role=="handplane" and phase>0.63:
        pic.line(x-14,22-lift,x+14,22-lift,STEEL,2)
    elif role=="handplane" and phase>0.46:
        pic.line(x,24,x+face*13,23,STEEL,3)
        pic.rect(x+face*11,22,3,3,GOLD)
    elif role=="lift" and phase>0.37:
        pic.rect(x+face*6,27,10,9,STEEL)
        pic.line(x+face*6,29,x+face*6+9,29,GOLD)

STRIKES = {
    "hellpod":"crush", "eagle500":"launch", "orbital":"plasma", "napalm":"burn",
    "eagle":"launch", "barrage":"fragment", "mine":"launch", "cryo":"freeze",
    "rocket":"launch", "chain":"fragment", "plasma":"plasma", "sniper":"fragment",
    "shotgun":"burst", "crossfire":"burst", "emp":"plasma", "crush":"crush",
    "fracture":"fragment", "rail":"fragment", "boom":"burst", "press":"crush", "magnet":"fragment",
}
SKY_ACTIONS = {"earth","iceplanet","blackhole","window","ship","globe","swallow","satellite","comet"}
AIR_STRIKES = {"eagle500","eagle","napalm","orbital","barrage"}
VISUALS = set()


def deployment(pic, name, x, f, hit):
    age=f-hit
    if -18<=age<0:
        color=RED if name in AIR_STRIKES else ARC
        pic.disc(x,42,2,color)
        if age%4!=0:
            pic.line(x,15+abs(age)//2,x,42,color)
        for side in (-1,1):
            pic.line(x+side*7,42,x+side*13,42,color)
    if name in ("hellpod","supply","supplybounce"):
        if -11<=age<0:
            art.pod(pic,x,f,hit,supply=name!="hellpod")
            trail=43-4*abs(age)
            pic.line(x,trail-11,x,trail,WHITE,2)
        elif age>=0:
            drift=max(0,age-3)*3 if name=="supplybounce" else 0
            lift=max(0,9-abs(age-7)*2) if name=="supplybounce" else 0
            y=GROUND-lift
            pic.poly([(x+drift-8,y-10),(x+drift+8,y-10),(x+drift+11,y-2),
                      (x+drift+7,y),(x+drift-7,y)],STEEL)
            pic.rect(x+drift-7,y-7,14,2,GOLD if name!="hellpod" else ARC)
            if name=="hellpod" and age>3:
                pic.line(x-6,y-11,x+1,y-16,STEEL,2)
            rings(pic,x,43,age)
    elif name in ("eagle500","eagle","napalm"):
        if -24<=age<=2:
            craft(pic,x+(age+9)*9,6,"eagle")
        if -10<=age<0:
            fall=42+age*4
            pic.line(x-2+age,fall-9,x,fall,WHITE,2)
            pic.disc(x,fall,3,GOLD)
        elif name=="eagle500":
            blast(pic,x,age,32)
        elif name=="napalm":
            for flame in range(-27,28,8):
                if 0<=age<25:
                    high=max(1,10-age//3+(flame+age)%7)
                    pic.poly([(x+flame-5,43),(x+flame+age%5,43-high),(x+flame+5,43)],FIRE)
                    pic.rect(x+flame,41,3,2,GOLD)
                    pic.disc(x+flame+age//3,33-age%9,2,DUST)
        else:
            for i,dx in enumerate((-18,0,18)):
                blast(pic,x+dx,age-i*3,13)
    elif name=="orbital":
        if -5<=age<=13:
            beam=x+age*4
            pic.rect(beam-5,0,11,43,ARC)
            pic.rect(beam-2,0,5,43,WHITE)
            pic.line(x-15,42,beam,42,FIRE,2)
            rings(pic,beam,43,max(0,age))
    else:
        for i,dx in enumerate((-25,9,24,-13)):
            impact=age-i*4
            if -5<=impact<0:
                pic.line(x+dx+impact*4,2,x+dx,43+impact*8,GOLD)
            blast(pic,x+dx,impact,13)


def rings(pic,x,y,age):
    if 0<=age<13:
        spread=3+age*4
        pic.line(x-spread,y-1,x-spread//2,y-1,DUST,2)
        pic.line(x+spread//2,y-1,x+spread,y-1,DUST,2)
        pic.rect(x-spread+2,y-age//2,3,2,STEEL)
        pic.rect(x+spread-4,y-age//3,4,2,DUST)


def blast(pic,x,age,power):
    if not 0<=age<22:
        return
    radius=max(2,min(power,5+age*4)-max(0,age-9)*2)
    if age<9:
        pic.disc(x,41-radius//3,radius,FIRE)
        pic.disc(x,40-radius//3,max(1,radius*2//3),GOLD)
        pic.disc(x,39-radius//3,max(1,radius//3),WHITE)
    else:
        for dx in (-8,0,8):
            pic.disc(x+dx+age//3,35-age//2, max(2,8-(age-8)//2),DUST)
    rings(pic,x,43,age)
    art.fragments(pic,x,36,age,FIRE,lift=11)


NEW_EFFECTS = {
    "quake","conveyor","press","tide","dish","comet","net","vend","floatgun","stack","flare","gust",
    "airlock","morsel","reflector","gap","sporetrap","magnet","hatch","fragstorm",
}


def extra_event(pic,name,x,f,age):
    if name=="quake" and 0<=age<19:
        for i in range(5):
            offset=(i-2)*13
            pic.line(x+offset,44,x+offset+4,42,INK)
            pic.disc(x+offset,38-(age+i*3)%10,1+i%3,DUST)
        rings(pic,x,43,age)
    elif name=="conveyor":
        pic.rect(34,42,253,5,ARMOR)
        for i in range(15):
            tick=35+(i*17+2*f)%250
            pic.line(tick,42,tick+2,44,STEEL)
    elif name=="press":
        if -17<=age<19:
            y=max(0,30-abs(age)*min(3,1+int(age<0)))
            pic.rect(x-4,0,9,y+2,STEEL)
            pic.rect(x-16,y,33,8,ARMOR)
            pic.line(x-14,y+3,x+14,y+3,GOLD,2)
            if age>=0:
                rings(pic,x,43,age)
    elif name=="tide":
        for i in range(4):
            y=39+i*2+round(sin(f*.25+i)*2)
            pic.line(x-135+i*31,y,x+129-i*11,y,ARC if i==0 else 1)
    elif name=="dish":
        tip=x+round(sin(f*.13)*9)
        pic.line(x,42,x,17,STEEL,3)
        pic.poly([(x-15,15),(x-9,24),(x+7,27),(x+13,20),(tip+12,12)],ARMOR)
        pic.line(x-12,16,tip+10,11,STEEL,2)
        pic.line(x+2,19,tip+3,7,ARC,2)
    elif name=="comet":
        pos=x+(age-10)*5
        pic.line(pos-28,3,pos+1,19,ARC,2)
        pic.line(pos-19,7,pos,17,STEEL,2)
        pic.disc(pos+2,19,5,2)
        pic.disc(pos+1,18,2,WHITE)
    elif name=="net":
        if -12<=age<16:
            y=16+max(0,age-3)
            span=min(15,age+13)
            for i in range(-2,3):
                tip=x+i*span//2
                pic.line(x-span,y+i*3,tip,y+9,ARC)
                pic.line(tip,y-8,x+span,y+i*3,STEEL)
    elif name=="vend":
        pic.rect(x-9,11,19,32,ARMOR)
        pic.rect(x-7,14,15,11,VISOR)
        pic.rect(x-4,30,9,5,INK)
        if 0<=age<20:
            pic.rect(x-3,32+min(age,8),6,4,GOLD)
            pic.rect(x+3,19,2,2,RED if age%2 else WHITE)
    elif name=="floatgun":
        y=19+round(sin(f*.25)*7)
        pic.disc(x,y,7,ARMOR)
        barrel=15 if f%15<9 else -15
        pic.line(x,y,x+barrel,y+2,STEEL,3)
        if 0<=age<25 and age%5==0:
            pic.line(x+barrel,y+2,x+barrel*3,y+8,GOLD)
    elif name=="stack" and age>=0:
        for i in range(4):
            pic.rect(x-13+i%2*13,37-i//2*7,12,6,STEEL)
            pic.line(x-12+i%2*13,39-i//2*7,x-3+i%2*13,39-i//2*7,GOLD)
    elif name=="flare" and -9<=age<18:
        pos=x+age*2
        y=8+abs(age)//2
        pic.disc(pos,y,3,WHITE)
        pic.line(pos-13,y-4,pos,y,RED,2)
        fragments_from(pic,pos,max(0,age),FIRE)
    elif name=="gust" and -5<=age<19:
        for i in range(8):
            px=x+(i-4)*15+age*4
            yy=8+i*4
            pic.line(px-13,yy,px+7,yy,DUST)
    elif name=="airlock":
        pic.rect(x-17,3,34,41,STEEL)
        pic.rect(x-13,6,26,38,INK)
        gap=13 if age<-8 else max(0,13-(age+8)*2)
        for side in (-1,1):
            edge=x+side*gap
            pic.rect(edge if side>0 else x-13,6,13-gap,36,ARMOR)
            pic.line(edge,7,edge,41,STEEL)
        pic.rect(x-2,5,4,2,ARC if gap else RED)
    elif name=="morsel" and 0<=age<22:
        pic.rect(x-15,40,31,3,STEEL)
        pic.rect(x-7,37,8-min(age//4,6),4,GOLD)
        pic.disc(x+9,39,2,RED)
    elif name=="reflector" and -7<=age<13:
        pic.line(x-57,31,x,24,ARC,2)
        pic.line(x,24,x+12+age*3,5,WHITE)
        pic.disc(x,24,4,STEEL)
    elif name=="gap":
        pic.poly([(x-13,42),(x+13,42),(x+7,48),(x-9,48)],INK)
    elif name=="sporetrap" and 0<=age<20:
        for i in range(8):
            pic.disc(x+(i-4)*6,41-(age*2+i*3)%19,2,SHINE)
    elif name=="magnet" and -9<=age<17:
        pic.line(x,2,x,12,STEEL,3)
        pic.rect(x-10,12,21,6,ARMOR)
        for i in range(5):
            pic.line(x-8+i*4,17,x-16+i*8,36,ARC)
        fragments_from(pic,x,age,STEEL)
    elif name=="hatch" and 0<=age<21:
        pic.line(x-8,25,x+8,25,STEEL,3)
        pic.disc(x,max(16,26-age),5,SHELL)
        pic.rect(x-3,max(14,24-age),2,2,RED)
    elif name=="fragstorm" and 0<=age<18:
        for i in range(9):
            arc=(i-4)*13+age*(i%3+2)
            pic.line(x+arc-6,(i*7+age*3)%HEIGHT,x+arc,(i*7+age*3)%HEIGHT,STEEL,2)


def draw_event(pic, cue, scene, f):
    name,x=cue.name,cue.x
    VISUALS.add(name)
    hit=round(cue.at*(scene.frames-1)/100)
    age=f-hit
    if name in NEW_EFFECTS:
        extra_event(pic,name,x,f,age)
    elif name in AIR_STRIKES or name in ("hellpod","supply","supplybounce"):
        deployment(pic,name,x,f,hit)
    elif name in ("globe","earth","iceplanet"):
        globe(pic,x,22 if name=="globe" else 23,f//2,name)
    elif name=="window":
        pic.rect(x-33,4,67,34,INK)
        pic.rect(x-30,6,61,29,1)
        globe(pic,x,22,f//3,"globe")
    elif name=="blackhole":
        for i in range(11):
            angle=f*.09+i*.65
            radius=17+(i%3)*7
            bx=x+round(cos(angle)*radius*1.35)
            by=22+round(sin(angle)*radius*.48)
            pic.line(bx,by,bx+4,by,(1,2,ARC)[i%3],1)
        pic.disc(x,22,10,INK)
        pic.line(x-13,24,x+12,21,SHINE,1)
    elif name in ("ship","eagle","satellite","swallow"):
        if name=="ship":
            craft(pic,x+(f-scene.frames//2)//2,10,"ship")
        elif name=="satellite":
            position=x+(f-hit)*2
            pic.rect(position-12,13,9,5,2)
            pic.rect(position+4,13,9,5,2)
            pic.rect(position-3,11,7,9,STEEL)
            pic.line(position-12,15,position+12,15,ARC)
        elif age<7:
            craft(pic,x-18+min(0,age)*4,17+min(0,age)//3,"eagle")
            art.fragments(pic,x-7,19,age,ARC,lift=4)
    elif name in ("pelican","brokenpelican"):
        if -32<=age<23:
            x=x+(age+4)*3 if age<-4 else x+max(0,age-9)*5
            y=28-max(0,-age-4)//2-max(0,age-9)
            craft(pic,x,y,"pelican",1 if name=="pelican" else -4)
            if name=="brokenpelican" and age>=0:
                pic.disc(x-17,y+5-age//4,3,DUST)
                if age%4==0:
                    pic.disc(x-15,y+9,2,FIRE)
            if 0<=age<9:
                rings(pic,x,44,age)
    elif name in ("flag","eggs","luggage","private"):
        if age<0:
            return
        if name=="flag":
            crest=sin(f*.24)*3
            pic.line(x,43,x,8,STEEL,2)
            pic.poly([(x+2,8),(x+15,10),(x+35,10+round(crest)),
                      (x+28,17+round(crest)),(x+2,15)],GOLD)
            pic.line(x+6,11,x+13,11,WHITE)
        elif name=="eggs":
            for i in range(4):
                pic.disc(x+i*7,40-i%2,3-i%2,SHINE)
                if age>12:
                    pic.line(x+i*7,38,x+i*7+4,32,SHELL,2)
        elif name=="luggage":
            for i in range(4):
                pic.rect(x+i*9,37-i%2*4,8,6+i%2*4,STEEL)
                pic.rect(x+i*9+2,39-i%2*4,4,1,GOLD)
        else:
            pic.rect(x-23,5,46,38,1)
            pic.rect(x-19,9,38,34,INK)
            pic.rect(x+9,25,4,2,GOLD)
            pic.rect(x-13,11,26,4,RED if (f//3)%2 else FIRE)
            if age<15:
                pic.line(x-27,19+age%4,x-24,16+age%4,WHITE)
                pic.line(x+25,16+age%3,x+28,13+age%3,WHITE)
    elif name in ("machine","shotgun","rocket","chain","flame","plasma","rail","sniper","crossfire","ricochet"):
        if -8<=age<4:
            weapon={"machine":6,"shotgun":1,"rocket":5,"chain":3,"flame":4,
                    "plasma":7,"rail":2,"sniper":0,"crossfire":6,"ricochet":2}[name]
            if name=="ricochet":
                pic.line(x-69,25,x,24,ARC,2)
                pic.line(x,24,x-34,7,WHITE)
                pic.line(x-34,7,x-61,30,GOLD)
            elif name=="crossfire":
                art.projectile(pic,x-82,x+65,25,weapon,f)
                art.projectile(pic,x-58,x+84,31,weapon,f+1)
            elif name=="plasma" and age<0:
                target=x+age*7
                pic.line(target-12,25,target,25,ARC,2)
                pic.disc(target,25,4,VISOR)
            else:
                art.projectile(pic,x-73,x,23+(age%2),weapon,f)
        if name=="rocket":
            blast(pic,x,age,14)
    elif name in ("venom","bounce","mine","cryo","fracture","crack","crush","heat","ice","boom","emp","fragments"):
        if name=="venom":
            if -11<=age<5:
                for i in (0,1,2):
                    t=max(0,age+11-i*2)
                    dx=max(0,65-t*6)
                    pic.disc(x+dx,22+t*t//8,3-i,SHINE)
            if 0<=age<26:
                pic.line(x-10-min(age,6),42,x+12+min(age,8),42,SHINE,2)
                pic.disc(x+age%11,40,1,WHITE)
        elif name=="bounce":
            if -18<=age<0:
                phase=(age+18)/18
                target=x+round(62*sin(phase*3.14159))
                pic.disc(target,40-round(18*abs(sin(phase*6.283))),3,GOLD)
            blast(pic,x,age,17)
        elif name=="mine":
            if -15<age<0:
                pic.rect(x-5,40,11,3,STEEL)
                pic.rect(x-2,39,5,2,RED if f%2 else GOLD)
            blast(pic,x,age,19)
        elif name=="cryo":
            if -10<=age<6:
                pic.disc(x+min(0,age)*5,29,3,ARC)
                pic.line(x-11,39,x+10,20,WHITE)
                fragments_from(pic,x,age+3,ARC)
        elif name=="crack":
            if 0<=age<28:
                pic.poly([(x-26,43),(x-10,41),(x+5,44),(x+19,40),(x+31,43),(x+39,48),(x-28,48)],INK)
                art.fragments(pic,x,42,age,STEEL,lift=3)
        elif name=="heat":
            if -8<=age<25:
                for i in range(4):
                    pic.disc(x+i*7-13,42-(f+i*2)%9,2,FIRE)
        elif name=="ice":
            if 0<=age<18:
                pic.line(x-22,42,x+28,42,ARC,2)
                pic.line(x-7,41,x+19,41,WHITE)
                fragments_from(pic,x,age,ARC)
        elif name=="emp":
            if 0<=age<13:
                radius=4+age*2
                for angle in range(0,12):
                    pic.rect(x+round(cos(angle*.524)*radius),
                             27+round(sin(angle*.524)*radius/2),2,2,ARC)
                if age<3:
                    pic.disc(x,27,5,WHITE)
        elif name=="boom":
            blast(pic,x,age,13)
            art.burst(pic,x,35,age)
        else:
            fragments_from(pic,x,age,SHINE)
    elif name in ("dust","spores","smoke","scan","alarm","marker","flash","spark","sweat","vote","firevote",
                  "heart","pass","jam","decoy","guard","jet","shield","sentry"):
        support(pic,name,x,f,age)
    else:
        raise ValueError(f"Unknown action: {name}")


def fragments_from(pic,x,age,color):
    art.fragments(pic,x,33,age,color,lift=7)


def support(pic,name,x,f,age):
    if name in ("dust","smoke","spores") and 0<=age<35:
        for j in range(11):
            px=x+(j-5)*7+age*2
            yy=34-((age+j*4)%19)
            color=2 if name=="spores" else (DUST if name=="dust" else 1)
            pic.disc(px,yy,1+(j%3),color)
    elif name in ("scan","marker","alarm") and -6<=age<16:
        color=RED if name!="scan" else ARC
        px=x+(age-2)*4 if name=="scan" else x
        pic.line(px,7,px,42,color)
        if name=="scan":
            pic.line(px-10,42,px,13,ARC)
            pic.line(px+10,42,px,13,ARC)
        elif f%4<2:
            pic.rect(px-9,6,19,3,color)
    elif name in ("flash","spark","sweat","vote","firevote","heart","pass","jam") and 0<=age<16:
        y=15-age//3
        if name=="heart":
            pic.disc(x-3,y,4,RED)
            pic.disc(x+3,y,4,RED)
            pic.poly([(x-7,y),(x+7,y),(x,y+8)],RED)
        elif name=="pass":
            pic.rect(x-17+age*3,23-abs(7-age),9,5,GOLD)
        elif name in ("vote","firevote"):
            pic.rect(x-2,y+5,5,5,FIRE if name=="firevote" else GOLD)
            pic.line(x,y+3,x,y-4,WHITE)
            pic.line(x-3,y-2,x,y-5,WHITE)
            pic.line(x+3,y-2,x,y-5,WHITE)
        elif name in ("jam","sweat"):
            pic.line(x,y,x,y+5,FIRE if name=="jam" else ARC,2)
            pic.rect(x,y+7,2,2,WHITE)
        else:
            fragments_from(pic,x,age,GOLD)
            if name=="flash" and age<3:
                pic.disc(x,25,9-age*2,WHITE)
    elif name in ("guard","decoy") and -4<=age<24:
        art.drone(pic,x+max(0,age-8)*3,15+round(sin(f*.63)*4))
        if age%4==0:
            pic.line(x,22,x+24,39,ARC)
    elif name=="jet" and -5<=age<18:
        plume=30-max(0,age)*2
        pic.poly([(x-7,plume),(x+7,plume),(x+4,plume+10),(x,plume+15),(x-4,plume+8)],FIRE)
        pic.line(x,plume,x,plume+9,WHITE,2)
    elif name=="shield" and -3<=age<20:
        for i in range(24):
            pic.rect(x+round(cos(i*.262)*23),26+round(sin(i*.262)*17),2,1,VISOR)
    elif name=="sentry" and age>=0:
        art.turret(pic,x,1 if age<13 else -1)
        if age%5==0:
            pic.disc(x+(19 if age<13 else -17),26,2,GOLD)


def render(scene, background, f):
    image=art.Raster(background.pixels)
    for cue in scene.cues:
        if cue.name in SKY_ACTIONS:
            draw_event(image,cue,scene,f)
    for cue in scene.cast:
        strike=None
        if cue.name in ("spider","worm") or cue.name.startswith("b") and cue.name[1:].isdigit():
            # Une frappe abat seulement les ennemis proches de son point d'impact.
            strikes=[]
            for event in scene.cues:
                if event.name in STRIKES:
                    moment=round(event.at*(scene.frames-1)/100)
                    pos=cue.x+(cue.at-cue.x)*moment/max(1,scene.frames-1)
                    if moment<=f and abs(pos-event.x)<53:
                        strikes.append((moment,event.name,event.x))
            if strikes:
                moment,name,x=min(strikes)
                strike=(STRIKES[name],x,moment)
        actor(image,cue,scene,f,strike)
    for cue in scene.cues:
        if cue.name not in SKY_ACTIONS:
            draw_event(image,cue,scene,f)
    return image

def scene_palette(scene):
    enemy=next((int(c.name[1:]) for c in scene.cast if c.name.startswith("b") and c.name[1:].isdigit()),0)
    armor=art.ENEMIES[enemy][1]
    if any(c.name in ("spider","worm") for c in scene.cast):
        armor=(0x507039,0xC5EB77)
    return SKINS[scene.setting]+(
        0x091323,0x4C5461,0x8B99A2,0xA1E3F1,0xF5CE55,0xF18A4D,0xFFF6D8,
        *armor,0xA38A77,0xD95063,0x85CDF4,
    )


def gif_preview(output, samples):
    gif=bytearray(b"GIF89a"+struct.pack("<HHBBB",WIDTH,HEIGHT,0x70,0,0))
    gif.extend(bytes.fromhex("21 FF 0B")+b"NETSCAPE2.0"+bytes.fromhex("03 01 00 00 00"))
    for palette, frames in samples:
        rgb=bytes(c for color in palette for c in color.to_bytes(3,"big"))
        for image in frames:
            # Frequent clear codes keep the illustrative export at a fixed five-bit code size.
            payload=bytearray()
            bits=acc=0
            for i, pixel in enumerate(bytes(image)+b"\x11"):
                for code in ((16,pixel) if i%12==0 else (pixel,)):
                    acc|=code<<bits
                    bits+=5
                    if bits>=8:
                        payload.append(acc&255)
                        acc>>=8
                        bits-=8
            if bits:
                payload.append(acc)
            gif.extend(bytes.fromhex("21 F9 04 04")+struct.pack("<H",2*INTERVAL//10)+bytes.fromhex("00 00 2C"))
            gif.extend(struct.pack("<HHHHB",0,0,WIDTH,HEIGHT,0x83)+rgb+bytes([4]))
            for i in range(0,len(payload),255):
                block=payload[i:i+255]
                gif.extend(bytes([len(block)])+block)
            gif.append(0)
    gif.append(0x3B)
    output.write_bytes(gif)


def main():
    parser=argparse.ArgumentParser(description="Crée le pack des 150 mini-scènes du M’PAD.")
    parser.add_argument("output",type=Path)
    args=parser.parse_args()
    args.output.mkdir(parents=True,exist_ok=True)
    art.WIDTH,art.HEIGHT=WIDTH,HEIGHT
    scenes=stories()
    binary=args.output/"helldiver.mpa"
    archive=args.output/"MPAD-Bandeau-150-histoires.zip"
    table=[]
    manifest=[]
    samples={}
    preview_names=("Un ver sous la ligne de mines","Peligro sur le tapis roulant",
                   "Un convoi suit la queue d'une comete","Le lance-filet attrape un volant",
                   "Capture du char par aimant","Le dernier salut avant le decollage")
    screenshot_names=preview_names+("L'araignee et son venin","Les deux avis sur le globe")
    screenshots={}
    with binary.open("wb") as target:
        target.write(struct.pack("<4s6H",b"MPB2",WIDTH,HEIGHT,0,0,len(scenes),0))
        target.write(bytes(len(scenes)*8))
        for i,scene in enumerate(scenes,1):
            table.append((target.tell(),scene.frames,INTERVAL))
            palette=scene_palette(scene)
            target.write(struct.pack("<16H",*(art.rgb565(color) for color in palette)))
            background=terrain(scene,i)
            shots=[]
            for frame in range(scene.frames):
                image=render(scene,background,frame)
                target.write(image.packed())
                if scene.name in preview_names and frame%2==0:
                    shots.append(image.pixels)
                if scene.name in screenshot_names and frame==int(scene.frames*.57):
                    colors=[color.to_bytes(3,"big") for color in palette]
                    screenshots[scene.name]=[b"".join(colors[c] for c in image.pixels[row*WIDTH:(row+1)*WIDTH])
                                             for row in range(HEIGHT)]
            if shots:
                samples[scene.name]=(palette,shots)
            manifest.append(f"{i:03d} | {scene.frames*INTERVAL/1000:4.2f} s | {scene.name}")
        target.seek(16)
        for record in table:
            target.write(struct.pack("<IHH",*record))
    header=("Copier animations/helldiver.mpa à la racine de la microSD en conservant le GIF de démarrage.\n"
            "Ce pack demande le firmware du bandeau pleine largeur.\n"
            "150 scénarios originaux en 320 × 48. Les durées sont indiquées ci-dessous.\n\n")
    with ZipFile(archive,"w",compression=ZIP_DEFLATED,compresslevel=5) as pack:
        pack.write(binary,"animations/helldiver.mpa")
        pack.writestr("LIRE-MOI.txt",header+"\n".join(manifest)+"\n")
    gif_preview(args.output/"apercu-anime.gif",[samples[name] for name in preview_names])
    images=[screenshots[name] for name in screenshot_names if name in screenshots]
    art.write_preview(args.output/"apercu-bandeau.png",images[:len(images)//2*2])
    print(f"{len(scenes)} histoires, {len(VISUALS)} effets, {binary.stat().st_size} octets. ZIP {archive.stat().st_size} octets.")


if __name__=="__main__":
    main()
