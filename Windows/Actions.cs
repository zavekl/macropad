using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace MPAD;
static class Actions {
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")]static extern uint SendInput(uint count,INPUT[] inputs,int size);
 [StructLayout(LayoutKind.Sequential)]struct INPUT{public uint type;public UNION data;}
 // Conserver la taille de l'union INPUT attendue par SendInput.
 [StructLayout(LayoutKind.Explicit)]struct UNION{[FieldOffset(0)]public KEYBDINPUT key;[FieldOffset(0)]public MOUSEINPUT mouse;}
 [StructLayout(LayoutKind.Sequential)]struct KEYBDINPUT{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
 [StructLayout(LayoutKind.Sequential)]struct MOUSEINPUT{public int x,y;public uint data,flags,time;public UIntPtr extra;}
 static INPUT Key(ushort vk,uint flags=0,ushort scan=0)
 {
  if(vk is >=0x21 and <=0x28 or 0x2C or 0x2D or 0x2E or 0x5B or 0x5C or 0x5D or 0x6F or 0xA3 or 0xA5 or >=0xA6 and <=0xB7) flags|=1;
  return new(){type=1,data=new UNION{key=new KEYBDINPUT{vk=vk,scan=scan,flags=flags}}};
 }
 static void Send(List<INPUT> list){if(SendInput((uint)list.Count,list.ToArray(),Marshal.SizeOf<INPUT>())!=list.Count)throw new InvalidOperationException("Action clavier bloquée par Windows");}
 public static void Shortcut(string s){var keys=new List<ushort>();foreach(var part in s.Split('+',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)){string name=part.ToUpperInvariant() switch {"CTRL"=>"ControlKey","SHIFT"=>"ShiftKey","ALT"=>"Menu","WIN"=>"LWin","ENTER"=>"Return","ESC"=>"Escape",_=>part.Length==1&&char.IsDigit(part[0])?"D"+part:part};if(!Enum.TryParse<Keys>(name,true,out var k)||(int)k>255||(int)k==0)throw new Exception("Touche inconnue : "+part);keys.Add((ushort)k);}var list=new List<INPUT>();foreach(var k in keys)list.Add(Key(k));for(int i=keys.Count-1;i>=0;i--)list.Add(Key(keys[i],2));if(list.Count>0)Send(list);}
 public static async Task<bool> SendStratagem(uint code,int length,Func<bool> active)
 {
  const int menuOpenMs=280;
  const int directionHoldMs=90;
  const int directionGapMs=90;
  const int codeConfirmMs=220;
  if(length is <1 or >9 || !active()) return false;
  IntPtr window=GetForegroundWindow();
  if(window==IntPtr.Zero || GetWindowThreadProcessId(window,out uint pid)==0) return false;
  try {
   using var game=Process.GetProcessById((int)pid);
   if(!game.ProcessName.Equals("helldivers2",StringComparison.OrdinalIgnoreCase)) return false;
  }catch(ArgumentException){return false;}
  bool ownsControl=(GetAsyncKeyState(0xA2)&0x8000)==0;
  bool Current()=>active() && window==GetForegroundWindow();
  // AZERTY : haut (Z), bas (S), gauche (Q), droite (D).
  ushort[] directionScans=[0x11,0x1F,0x1E,0x20];
  if(!Current()) return false;
  try {
   if(ownsControl) Send([Key(0,8,0x1D)]);
   await Task.Delay(menuOpenMs);
   for(int i=0;i<length;++i) {
    if(!Current()) return false;
    ushort scan=directionScans[(code>>(i*2))&3];
    try {
     Send([Key(0,8,scan)]);
     await Task.Delay(directionHoldMs);
    } finally { Send([Key(0,10,scan)]); }
    await Task.Delay(i+1<length ? directionGapMs : codeConfirmMs);
   }
  } finally { if(ownsControl) Send([Key(0,10,0x1D)]); }

  return Current();
 }
 static void Text(string s){var list=new List<INPUT>();foreach(char c in s){list.Add(Key(0,4,c));list.Add(Key(0,6,c));}if(list.Count>0)Send(list);}

 static void Open(string target)
 {
  const string discord = "discord://-/channels/@me";
  const string spotify = "spotify:";
  try { Launch(target); }
  catch(Win32Exception error) when(error.NativeErrorCode is 2 or 3 or 1155)
  {
   if(target == discord) Launch("https://discord.com/app");
   else if(target == spotify) Launch("https://open.spotify.com/");
   else if(target.Equals("chrome.exe", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Google Chrome est introuvable. Installe-le pour utiliser cette action.", error);
   else throw;
  }

  static void Launch(string destination)
  {
   using var process=Process.Start(new ProcessStartInfo(destination) { UseShellExecute=true });
  }
 }

 public static async Task<string?> Execute(string script)
 {
  string? feedback=null;
  foreach(string line in script.Replace("\r","").Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
  {
   var parts=line.Split(':',2);
   string argument=parts.Length>1?parts[1]:"";
   switch(parts[0].Trim().ToLowerInvariant())
   {
    case "key": Shortcut(argument); break;
    case "text": Text(argument); break;
    case "open": Open(argument); break;
    case "wait": await Task.Delay(Math.Clamp(int.Parse(argument),0,10000)); break;
    case "volume+": Shortcut("VolumeUp"); break;
    case "volume-": Shortcut("VolumeDown"); break;
    case "mute": Shortcut("VolumeMute"); break;
    case "play": Shortcut("MediaPlayPause"); break;
    case "next": Shortcut("MediaNextTrack"); break;
    case "previous": Shortcut("MediaPreviousTrack"); break;
    case "audio+": feedback=AudioOutputs.Cycle(1); break;
    case "audio-": feedback=AudioOutputs.Cycle(-1); break;
    default: throw new Exception("Commande inconnue : "+parts[0]);
   }
  }
  return feedback;
 }
}
