using System;
using System.Buffers.Binary;
using System.Linq;

namespace MPAD;

sealed class GalacticMap
{
    const int Grid=48, Capacity=80, RecordSize=33, Header=7;
    public const int BasePacketSize=Header+Capacity*RecordSize+Grid*Grid;
    const int RankedRecordSize=28;
    readonly record struct Sector(string Name, MapWorld[] Worlds, double X, double Y);

    public string[] Sectors { get; }
    public byte[] Packet { get; }

    public GalacticMap(MapWorld[] worlds,Action<byte[],int,int,string> writeName)
    {
        var sectors=worlds.Where(world=>!string.IsNullOrWhiteSpace(world.Sector))
            .GroupBy(world=>world.Sector,StringComparer.OrdinalIgnoreCase)
            .Select(group=>new Sector(group.Key,group.ToArray(),group.Average(p=>p.X),group.Average(p=>p.Y)))
            .OrderBy(sector=>sector.Name,StringComparer.OrdinalIgnoreCase).Take(Capacity).ToArray();
        Sectors=sectors.Select(sector=>sector.Name).ToArray();
        Packet=new byte[BasePacketSize+3*RankedRecordSize];
        Packet[0]=(byte)sectors.Length;
        const int cells=Header+Capacity*RecordSize;
        Array.Fill(Packet,byte.MaxValue,cells,Grid*Grid);
        for(int faction=2;faction<=4;++faction)
            BinaryPrimitives.WriteUInt16LittleEndian(Packet.AsSpan(1+(faction-2)*2),
                (ushort)worlds.Count(world=>world.Owner==faction));
        var ranked=worlds.Where(p=>p.Id is >=0 and <ushort.MaxValue && p.Players is >0 and <uint.MaxValue &&
                Array.FindIndex(Sectors,s=>s.Equals(p.Sector,StringComparison.OrdinalIgnoreCase))>=0)
            .OrderByDescending(p=>p.Players).ThenBy(p=>p.Id).Take(3);
        int rankOffset=BasePacketSize;
        foreach(var planet in ranked) {
            var record=Packet.AsSpan(rankOffset,RankedRecordSize);
            BinaryPrimitives.WriteUInt16LittleEndian(record,(ushort)planet.Id);
            record[2]=(byte)Array.FindIndex(Sectors,s=>s.Equals(planet.Sector,StringComparison.OrdinalIgnoreCase));
            BinaryPrimitives.WriteUInt32LittleEndian(record[3..],planet.Players);
            writeName(Packet,rankOffset+7,20,planet.Name);
            rankOffset+=RankedRecordSize;
        }
        if(sectors.Length==0) return;

        var earth=worlds.FirstOrDefault(world=>world.Id==0);
        double originX=earth?.X??0, originY=earth?.Y??0;
        double radius=Math.Clamp(worlds.Max(world=>Math.Sqrt(
            Math.Pow(world.X-originX,2)+Math.Pow(world.Y-originY,2)))*1.12,0.12,4);
        int Coord(double x)=>(int)Math.Clamp(Math.Round((x/radius*0.5+0.5)*255),0,255);

        for(int i=0;i<sectors.Length;++i)
        {
            var sector=sectors[i];
            int offset=Header+i*RecordSize;
            int[] held=new int[5], threats=new int[5];
            foreach(var world in sector.Worlds) {
                ++held[world.Owner];
                ++threats[world.Threat];
            }
            int owner=Enumerable.Range(2,3).OrderByDescending(f=>held[f]).First();
            int threat=Enumerable.Range(2,3).OrderByDescending(f=>threats[f]).First();
            var fronts=sector.Worlds.Where(world=>world.Kind>0 || world.Threat>=2).ToArray();
            var measures=fronts.Where(world=>world.Progress<=100).Select(world=>world.Progress).ToArray();
            Packet[offset]=(byte)Coord(sector.X-originX);
            Packet[offset+1]=(byte)Coord(originY-sector.Y);
            Packet[offset+2]=(byte)(held[owner]>0?owner:held[1]>0?1:0);
            Packet[offset+3]=(byte)(threats[threat]>0?threat:0);
            Packet[offset+4]=(byte)Math.Min(255,sector.Worlds.Length);
            Packet[offset+5]=(byte)Math.Min(255,held[1]);
            Packet[offset+6]=(byte)Math.Min(255,fronts.Length);
            Packet[offset+7]=measures.Length==0?byte.MaxValue:(byte)Math.Round(measures.Average(v=>(double)v));
            writeName(Packet,offset+8,24,sector.Name);
        }

        for(int y=0;y<Grid;++y) for(int x=0;x<Grid;++x)
        {
            double px=(2.0*x+1)/Grid-1, py=(2.0*y+1)/Grid-1;
            if(px*px+py*py>1) continue;
            double nearest=double.PositiveInfinity;
            for(int i=0;i<sectors.Length;++i)
            {
                double dx=originX+px*radius-sectors[i].X, dy=originY-py*radius-sectors[i].Y;
                double distance=dx*dx+dy*dy;
                if(distance>=nearest) continue;
                nearest=distance;
                Packet[cells+y*Grid+x]=(byte)i;
            }
        }
    }
}
