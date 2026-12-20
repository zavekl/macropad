using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MPAD;

static class AudioOutputs
{
    const int Render = 0, Capture = 1, Console = 0, Multimedia = 1, Communications = 2, Active = 1;
    static readonly Guid EnumeratorClass = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    static readonly Guid PolicyClass = new("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");

    public static string Cycle(int direction)
    {
        var enumerator = Create<IMMDeviceEnumerator>(EnumeratorClass);
        IMMDeviceCollection? collection = null;
        IMMDevice? current = null;
        try
        {
            enumerator.EnumAudioEndpoints(Render, Active, out collection);
            collection.GetCount(out uint count);
            if (count == 0) return "Aucune sortie audio disponible";
            if (count == 1) return "Une seule sortie audio disponible";
            enumerator.GetDefaultAudioEndpoint(Render, Multimedia, out current);
            current.GetId(out string currentId);
            var outputs = new List<(string Id, string Name)>();
            for (uint i = 0; i < count; i++)
            {
                collection.Item(i, out var item);
                try
                {
                    item.GetId(out string id);
                    outputs.Add((id, ReadName(item)));
                }
                finally { Release(item); }
            }

            outputs.Sort((a, b) =>
            {
                int order = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
                return order != 0 ? order : StringComparer.Ordinal.Compare(a.Id, b.Id);
            });
            int index = outputs.FindIndex(output => output.Id == currentId);
            int next = index < 0 ? (direction > 0 ? 0 : outputs.Count - 1)
                : (index + direction + outputs.Count) % outputs.Count;
            var target = outputs[next];
            var policy = Create<IPolicyConfig>(PolicyClass);
            try
            {
                policy.SetDefaultEndpoint(target.Id, Multimedia);
                policy.SetDefaultEndpoint(target.Id, Console);
            }
            finally { Release(policy); }
            return "Sortie audio  ·  " + target.Name;
        }
        finally
        {
            Release(current);
            Release(collection);
            Release(enumerator);
        }
    }

    public sealed record Input(string Id, string Name);

    public static Input[] ListInputs()
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDeviceCollection? collection = null;
        try
        {
            enumerator = Create<IMMDeviceEnumerator>(EnumeratorClass);
            enumerator.EnumAudioEndpoints(Capture, Active, out collection);
            collection.GetCount(out uint count);
            var inputs = new List<Input>();
            for (uint i = 0; i < count; ++i)
            {
                collection.Item(i, out var item);
                try
                {
                    item.GetId(out string id);
                    inputs.Add(new(id, ReadName(item, "Micro Windows")));
                }
                finally { Release(item); }
            }
            inputs.Sort((a,b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Name,b.Name));
            return inputs.ToArray();
        }
        catch (COMException) { return []; }
        finally { Release(collection); Release(enumerator); }
    }

    public static bool? MicrophoneMute(string inputId, bool toggle = false)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? microphone = null;
        object? activated = null;
        try
        {
            enumerator = Create<IMMDeviceEnumerator>(EnumeratorClass);
            if (inputId.Length>0)
            {
                if (enumerator.GetDevice(inputId, out microphone)<0) return null;
            }
            else
            {
                try { enumerator.GetDefaultAudioEndpoint(Capture, Communications, out microphone); }
                catch (COMException ex) when (ex.HResult==unchecked((int)0x80070490))
                { enumerator.GetDefaultAudioEndpoint(Capture, Multimedia, out microphone); }
            }
            Guid iid=typeof(IAudioEndpointVolume).GUID;
            const uint clsctxAll=23;
            microphone.Activate(ref iid, clsctxAll, IntPtr.Zero, out activated);
            if (activated is not IAudioEndpointVolume volume) return null;
            volume.GetMute(out bool muted);
            if (toggle)
            {
                volume.SetMute(!muted, IntPtr.Zero);
                volume.GetMute(out muted);
            }
            return muted;
        }
        catch (COMException) { return null; }
        finally { Release(activated); Release(microphone); Release(enumerator); }
    }

    static string ReadName(IMMDevice device,string fallback="Sortie Windows")
    {
        IPropertyStore? store = null;
        try
        {
            device.OpenPropertyStore(0, out store);
            var key = new PropertyKey { Format = new("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 };
            store.GetValue(ref key, out var value);
            try { return value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) ?? fallback : fallback; }
            finally { PropVariantClear(ref value); }
        }
        catch (COMException) { return fallback; }
        finally { Release(store); }
    }

    static T Create<T>(Guid id) => (T)Activator.CreateInstance(Type.GetTypeFromCLSID(id, true)!)!;
    static void Release(object? value) { if (value != null) Marshal.ReleaseComObject(value); }

    [StructLayout(LayoutKind.Sequential)]
    struct PropertyKey { public Guid Format; public uint Id; }
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr Pointer;
    }
    [DllImport("ole32.dll")]
    static extern int PropVariantClear(ref PropVariant value);

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int state, out IMMDeviceCollection devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, uint clsctx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        void OpenPropertyStore(int access, out IPropertyStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    // The unused methods preserve the order of the native IAudioEndpointVolume vtable.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify();
        void UnregisterControlChangeNotify();
        void GetChannelCount();
        void SetMasterVolumeLevel();
        void SetMasterVolumeLevelScalar();
        void GetMasterVolumeLevel();
        void GetMasterVolumeLevelScalar();
        void SetChannelVolumeLevel();
        void SetChannelVolumeLevelScalar();
        void GetChannelVolumeLevel();
        void GetChannelVolumeLevelScalar();
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, IntPtr eventContext);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount();
        void GetAt();
        void GetValue(ref PropertyKey key, out PropVariant value);
    }

    // Windows uses this COM interface to change the default playback endpoint.
    // The unused slots preserve the vtable order.
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void GetMixFormat();
        void GetDeviceFormat();
        void ResetDeviceFormat();
        void SetDeviceFormat();
        void GetProcessingPeriod();
        void SetProcessingPeriod();
        void GetShareMode();
        void SetShareMode();
        void GetPropertyValue();
        void SetPropertyValue();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }
}
