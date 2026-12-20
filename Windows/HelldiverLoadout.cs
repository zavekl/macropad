using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MPAD;

sealed class HelldiverLoadout
{
    internal sealed record Slot(uint Code=0,byte Length=0,ushort CatalogId=0);
    sealed record Store(int Planet=-1,string PlanetName="",Dictionary<int,Slot>? Slots=null);
    static readonly string Pathname=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MPAD","helldiver-loadout.json");
    Store store=Load();
    readonly Slot[] missionDefaults=new Slot[2];

    public void BeginMission() {
        var reinforce=HelldiverCatalog.Get(0x7AD2);
        var resupply=HelldiverCatalog.Get(0x4A00);
        missionDefaults[0]=new Slot(reinforce.Code,reinforce.Length,0x7AD2);
        missionDefaults[1]=new Slot(resupply.Code,resupply.Length,0x4A00);
    }
    public int Planet => store.Planet;
    public string PlanetName => store.PlanetName;

    public Slot Get(int index) {
        if(index is <0 or >6) return new();
        if(index is 4 or 5) return missionDefaults[index-4] ?? new();
        if(index==6 && Planet<0) return new();
        return store.Slots?.GetValueOrDefault(Key(index,Planet)) is { Length:<=9 } slot ? slot : new();
    }

    public void Select(MapWorld planet) => Commit(store with {Planet=planet.Id,PlanetName=planet.Name});

    public bool Set(int index,uint code,int length,int planet,ushort catalogId=0) {
        if(index is <0 or >6 || length is <0 or >9 ||
            (index==6 && (Planet<0 || Planet!=planet))) return false;
        if(index is 4 or 5) {
            missionDefaults[index-4]=length==0?new Slot():new Slot(code&((1u<<(2*length))-1),(byte)length,catalogId);
            return true;
        }
        int key=Key(index,Planet);
        var slots=store.Slots is { } current?new Dictionary<int,Slot>(current):new();
        if(length==0) slots.Remove(key);
        else slots[key]=new(code&((1u<<(2*length))-1),(byte)length,catalogId);
        Commit(store with {Slots=slots});
        return true;
    }

    // Keep the keys already stored for the first two planetary slots.
    static int Key(int index,int planet) => index<4?index:index==6?8196+planet:2*planet+index;

    void Commit(Store next) {
        Directory.CreateDirectory(Path.GetDirectoryName(Pathname)!);
        File.WriteAllText(Pathname+".tmp",JsonSerializer.Serialize(next));
        File.Move(Pathname+".tmp",Pathname,true);
        store=next;
    }
    static Store Load() {
        try {
            var value=JsonSerializer.Deserialize<Store>(File.ReadAllText(Pathname));
            if(value?.Planet is >=-1 and <4096) return value;
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(JsonException){}
        return new();
    }

    public byte[] Encode(MapWorld[] worlds,ref int page,Action<byte[],int,int,string> writeName,byte sector=255,MapWorld? selectedWorld=null,byte selectedSector=255) {
        int pages=Math.Max(1,(worlds.Length+7)/8);
        page=Math.Clamp(page,0,pages-1);
        var points=worlds.Skip(page*8).Take(8).ToArray();
        var bytes=new byte[362];
        bytes[295]=sector;
        bytes[296]=selectedSector;
        bytes[297]=selectedWorld?.Kind??0;
        bytes[298]=selectedWorld?.Owner??0;
        bytes[299]=selectedWorld?.Threat??0;
        bytes[300]=selectedWorld?.Progress??byte.MaxValue;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(301),selectedWorld?.Players??uint.MaxValue);
        if(selectedWorld is { } world) writeName(bytes,305,24,world.Sector);
        bytes[0]=(byte)page;bytes[1]=(byte)pages;bytes[2]=(byte)points.Length;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(3),
            Planet>=0?(ushort)Planet:ushort.MaxValue);
        writeName(bytes,5,24,PlanetName??"");
        for(int i=0;i<7;++i) {
            var slot=Get(i);
            int offset=30+7*i;
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset),slot.Code);
            bytes[offset+4]=slot.Length;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset+5),slot.CatalogId);
        }
        if(points.Length==0) return bytes;
        double minX=worlds.Min(p=>p.X),maxX=worlds.Max(p=>p.X);
        double minY=worlds.Min(p=>p.Y),maxY=worlds.Max(p=>p.Y);
        double height=sector==255?79:218;
        double scale=Math.Min(266/Math.Max(0.04,maxX-minX),height/Math.Max(0.04,maxY-minY));
        for(int i=0;i<points.Length;++i) {
            var point=points[i];
            int offset=79+27*i;
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset),(ushort)point.Id);
            bytes[offset+2]=(byte)Math.Clamp(Math.Round(127.5+(point.X-(minX+maxX)/2)*scale*255/266),0,255);
            bytes[offset+3]=(byte)Math.Clamp(Math.Round(127.5-(point.Y-(minY+maxY)/2)*scale*255/height),0,255);
            bytes[offset+4]=(byte)(point.Kind|point.Owner<<2);bytes[offset+5]=point.Progress;
            writeName(bytes,offset+6,20,point.Name);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(330+4*i),point.Players);
        }
        return bytes;
    }
}
