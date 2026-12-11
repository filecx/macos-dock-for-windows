using System;
using System.Runtime.InteropServices;

namespace DoubaoDock
{
    // 系统主音量：走 Core Audio 的 IAudioEndpointVolume，直接读写默认播放设备。
    // 只用这一个接口，够画滑块和静音就行了。
    internal static class AudioControl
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

        private static IAudioEndpointVolume _vol;

        private static IAudioEndpointVolume Get()
        {
            if (_vol != null) return _vol;
            var en = (IMMDeviceEnumerator)(new MMDeviceEnumerator());
            IMMDevice dev;
            if (en.GetDefaultAudioEndpoint(0, 1, out dev) != 0) return null;   // eRender / eMultimedia
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object o;
            if (dev.Activate(ref iid, 1, IntPtr.Zero, out o) != 0) return null;
            _vol = o as IAudioEndpointVolume;
            return _vol;
        }

        // 设备被拔掉/切换时会抛，清掉缓存下次重来
        private static void Drop() { _vol = null; }

        internal static int Volume          // 0-100，失败返回 -1
        {
            get
            {
                try
                {
                    var v = Get(); if (v == null) return -1;
                    float f; if (v.GetMasterVolumeLevelScalar(out f) != 0) { Drop(); return -1; }
                    return (int)Math.Round(f * 100);
                }
                catch { Drop(); return -1; }
            }
        }

        internal static bool Muted
        {
            get
            {
                try
                {
                    var v = Get(); if (v == null) return false;
                    bool m; if (v.GetMute(out m) != 0) { Drop(); return false; }
                    return m;
                }
                catch { Drop(); return false; }
            }
        }

        internal static void SetVolume(int pct)
        {
            try
            {
                var v = Get(); if (v == null) return;
                if (pct < 0) pct = 0; if (pct > 100) pct = 100;
                Guid ctx = Guid.Empty;
                if (v.SetMasterVolumeLevelScalar(pct / 100f, ref ctx) != 0) Drop();
            }
            catch { Drop(); }
        }

        internal static void SetMute(bool on)
        {
            try
            {
                var v = Get(); if (v == null) return;
                Guid ctx = Guid.Empty;
                if (v.SetMute(on, ref ctx) != 0) Drop();
            }
            catch { Drop(); }
        }
    }
}
