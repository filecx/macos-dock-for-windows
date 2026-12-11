using System;
using System.Runtime.InteropServices;

// 音量接口试验程序：get / set <0-100> / mute on|off
public class VolTest
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        int RegisterEndpointNotificationCallback(IntPtr client);
        int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams,
                     [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        int OpenPropertyStore(uint access, out IntPtr store);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        int GetState(out uint state);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr notify);
        int UnregisterControlChangeNotify(IntPtr notify);
        int GetChannelCount(out uint count);
        int SetMasterVolumeLevel(float level, ref Guid ctx);
        int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        int GetMasterVolumeLevel(out float level);
        int GetMasterVolumeLevelScalar(out float level);
        int SetChannelVolumeLevel(uint ch, float level, ref Guid ctx);
        int SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
        int GetChannelVolumeLevel(uint ch, out float level);
        int GetChannelVolumeLevelScalar(uint ch, out float level);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        int GetVolumeStepInfo(out uint step, out uint count);
        int VolumeStepUp(ref Guid ctx);
        int VolumeStepDown(ref Guid ctx);
        int QueryHardwareSupport(out uint mask);
        int GetVolumeRange(out float min, out float max, out float inc);
    }

    private static IAudioEndpointVolume Open()
    {
        var en = (IMMDeviceEnumerator)(new MMDeviceEnumerator());
        IMMDevice dev;
        int hr = en.GetDefaultAudioEndpoint(0, 1, out dev);   // eRender, eMultimedia
        if (hr != 0) throw new COMException("GetDefaultAudioEndpoint", hr);
        Guid iid = typeof(IAudioEndpointVolume).GUID;
        object o;
        hr = dev.Activate(ref iid, 1 /*CLSCTX_INPROC_SERVER*/, IntPtr.Zero, out o);
        if (hr != 0) throw new COMException("Activate", hr);
        return (IAudioEndpointVolume)o;
    }

    public static void Main(string[] args)
    {
        try
        {
            var v = Open();
            Guid ctx = Guid.Empty;
            string cmd = args.Length > 0 ? args[0] : "get";
            if (cmd == "get")
            {
                float cur; v.GetMasterVolumeLevelScalar(out cur);
                bool mute; v.GetMute(out mute);
                Console.WriteLine("volume=" + (int)Math.Round(cur * 100) + " mute=" + mute);
            }
            else if (cmd == "set")
            {
                float want = float.Parse(args[1]) / 100f;
                int hr = v.SetMasterVolumeLevelScalar(want, ref ctx);
                float cur; v.GetMasterVolumeLevelScalar(out cur);
                Console.WriteLine("hr=" + hr + " now=" + (int)Math.Round(cur * 100));
            }
            else if (cmd == "mute")
            {
                int hr = v.SetMute(args[1] == "on", ref ctx);
                bool mute; v.GetMute(out mute);
                Console.WriteLine("hr=" + hr + " mute=" + mute);
            }
            else if (cmd == "up") { int hr = v.VolumeStepUp(ref ctx); Console.WriteLine("hr=" + hr); }
            else if (cmd == "down") { int hr = v.VolumeStepDown(ref ctx); Console.WriteLine("hr=" + hr); }
            else Console.WriteLine("用法: get | set <0-100> | mute on|off | up | down");
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERR " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}
