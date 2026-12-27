using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace WaveStudio
{
    // Endpoint volume is scoped to the single active Wave Buds stereo endpoint.
    // No fall-back to the default speakers. Never opens a microphone.
    internal sealed class StereoVolume : IDisposable
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class AudioEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnum
        {
            void EnumAudioEndpoints(int direction, int state, out IDevices devices);
            void GetDefaultAudioEndpoint(int direction, int role, out IDevice device);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices
        {
            void GetCount(out int count);
            void Item(int i, out IDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            void Activate(ref Guid iid, int context, IntPtr activation, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
            void OpenPropertyStore(int mode, out IProperties properties);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            void GetState(out int state);
        }
        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey { internal Guid Format; internal int Id; }
        [StructLayout(LayoutKind.Explicit, Size = 24)]
        struct PropertyValue
        {
            [FieldOffset(0)] internal ushort Type;
            [FieldOffset(8)] internal IntPtr Value;
        }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropertyValue value);
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IProperties
        {
            void GetCount(out int count);
            void GetAt(int index, out PropertyKey key);
            void GetValue(ref PropertyKey key, out PropertyValue value);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume
        {
            void RegisterControlChangeNotify(IntPtr callback);
            void UnregisterControlChangeNotify(IntPtr callback);
            void GetChannelCount(out int channels);
            void SetMasterVolumeLevel(float db, IntPtr context);
            void SetMasterVolumeLevelScalar(float fraction, IntPtr context);
            void GetMasterVolumeLevel(out float db);
            void GetMasterVolumeLevelScalar(out float fraction);
            void SetChannelVolumeLevel(int channel, float db, IntPtr context);
            void SetChannelVolumeLevelScalar(int channel, float fraction, IntPtr context);
            void GetChannelVolumeLevel(int channel, out float db);
            void GetChannelVolumeLevelScalar(int channel, out float fraction);
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool value, IntPtr context);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool value);
        }

        IDevice target;
        IVolume volume;
        internal int Level { get; private set; }
        internal bool Muted { get; private set; }
        internal bool Available => target != null && volume != null;
        internal string Endpoint { get; private set; }
        DateTime nextLookup;

        static void Release(object obj) { if (obj != null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj); }
        static string ReadString(IProperties props, string fmt, int number)
        {
            var key = new PropertyKey {Format = new Guid(fmt), Id = number};
            PropertyValue value = default(PropertyValue);
            try
            {
                props.GetValue(ref key, out value);
                if (value.Type == 31) return Marshal.PtrToStringUni(value.Value) ?? "";
                return "";
            }
            finally { PropVariantClear(ref value); }
        }
        internal static bool Matches(string text)
        {
            return !String.IsNullOrEmpty(text) &&
                Regex.IsMatch(text, @"\bJBL\s+WAVE\s+BUDS\b(?!\s*(?:2|PLUS))", RegexOptions.IgnoreCase) &&
                !Regex.IsMatch(text, @"Hands[- ]?Free|AG Audio|гарнитур|HFP|Headset|\-LE\b", RegexOptions.IgnoreCase);
        }

        void Lookup()
        {
            IEnum enumerator = null;
            IDevices devices = null;
            try
            {
                enumerator = (IEnum)new AudioEnumerator();
                enumerator.EnumAudioEndpoints(0, 1, out devices);
                devices.GetCount(out int n);
                for (int i = 0; i < n; i++)
                {
                    IDevice device = null; IProperties properties = null;
                    try
                    {
                        devices.Item(i, out device);
                        device.OpenPropertyStore(0, out properties);
                        string friendly = ReadString(properties, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
                        string adapter = ReadString(properties, "026E516E-B814-414B-83CD-856D6FEF4822", 2);
                        if (!Matches(friendly + " " + adapter)) continue;
                        if (target != null) { Dispose(); return; }
                        Guid iid = typeof(IVolume).GUID;
                        device.Activate(ref iid, 23, IntPtr.Zero, out object control);
                        volume = (IVolume)control;
                        Endpoint = friendly;
                        target = device;
                        device = null;
                    }
                    finally { Release(properties); Release(device); }
                }
            }
            finally { Release(devices); Release(enumerator); }
        }
        bool Active()
        {
            if (!Available) return false;
            target.GetState(out int state);
            return state == 1;
        }
        internal bool Poll()
        {
            try
            {
                if (Available && !Active()) Dispose();
                if (!Available && DateTime.UtcNow >= nextLookup)
                {
                    nextLookup = DateTime.UtcNow.AddSeconds(4);
                    Lookup();
                }
                if (!Available) return false;
                volume.GetMasterVolumeLevelScalar(out float level);
                volume.GetMute(out bool mute);
                Level = Math.Max(0, Math.Min(100, (int)Math.Round(level * 100)));
                Muted = mute;
                return true;
            }
            catch { Dispose(); return false; }
        }
        internal bool SetLevel(int percent)
        {
            try
            {
                if (!Active()) return false;
                volume.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, percent)) / 100f, IntPtr.Zero);
                return Poll();
            }
            catch { Dispose(); return false; }
        }
        internal bool ToggleMute()
        {
            try
            {
                if (!Active()) return false;
                volume.GetMute(out bool muted);
                volume.SetMute(!muted, IntPtr.Zero);
                return Poll();
            }
            catch { Dispose(); return false; }
        }
        public void Dispose()
        {
            Release(volume); volume = null;
            Release(target); target = null;
            Endpoint = null;
        }
    }
}

