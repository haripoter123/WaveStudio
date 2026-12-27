using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace WaveStudio
{
    internal sealed class PairedBud
    {
        internal ulong Address;
        internal bool Connected;
        internal string Name;
    }

    internal static class Classic
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Search
        {
            internal int Size, Authenticated, Remembered, Unknown, Connected, Inquiry;
            internal byte Timeout;
            internal IntPtr Radio;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct RadioDevice
        {
            internal int Size;
            internal ulong Address;
            internal int DeviceClass, Connected, Remembered, Authenticated;
            // Two SYSTEMTIME structures, 16 bytes each.
            internal uint A, B, C, D, E, F, G, H;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=248)] internal string Name;
        }

        [DllImport("bthprops.cpl", ExactSpelling=true, SetLastError=true)]
        static extern IntPtr BluetoothFindFirstDevice(ref Search parameters, ref RadioDevice device);
        [DllImport("bthprops.cpl", ExactSpelling=true, SetLastError=true)]
        static extern bool BluetoothFindNextDevice(IntPtr handle, ref RadioDevice device);
        [DllImport("bthprops.cpl", ExactSpelling=true)]
        static extern bool BluetoothFindDeviceClose(IntPtr handle);

        // Windows may suppress duplicate LE advertisements while audio is active.
        // An address is only a connection hint; Session.Verify still checks the
        // paired classic device. Read nothing except the name and connection time.
        internal static ulong RecentHint()
        {
            try
            {
                using (var devices = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices"))
                {
                    if(devices==null)return 0;
                    ulong address=0;
                    long latest=0;
                    foreach(var id in devices.GetSubKeyNames())
                    using(var sub=devices.OpenSubKey(id))
                    {
                        var name=sub?.GetValue("Name") as byte[];
                        if(name==null || !Encoding.UTF8.GetString(name).TrimEnd('\0').Equals("JBL WAVE BUDS-LE",StringComparison.OrdinalIgnoreCase)) continue;
                        object time=sub.GetValue("LastConnected");
                        long stamp=time is long l?l:time is byte[] b&&b.Length>=8?BitConverter.ToInt64(b,0):0;
                        if(stamp<=latest||id.Length!=12)continue;
                        var at=DateTime.FromFileTimeUtc(stamp);
                        if(Math.Min(Math.Abs((DateTime.Now-at).TotalMinutes), Math.Abs((DateTime.UtcNow-at).TotalMinutes))>15) continue;
                        address=Convert.ToUInt64(id,16);latest=stamp;
                    }
                    return address;
                }
            }
            catch{return 0;}
        }

        internal static List<PairedBud> GetPaired()
        {
            var devices = new List<PairedBud>();
            var search = new Search { Size = Marshal.SizeOf(typeof(Search)), Authenticated = 1, Remembered = 1, Connected = 1 };
            var entry = new RadioDevice { Size = Marshal.SizeOf(typeof(RadioDevice)) };
            var handle = BluetoothFindFirstDevice(ref search, ref entry);
            if (handle == IntPtr.Zero) return devices;
            try
            {
                do
                {
                    if (entry.Authenticated == 0 || entry.Address == 0 || String.IsNullOrEmpty(entry.Name)) continue;
                    if (!String.Equals(entry.Name.Trim(), "JBL WAVE BUDS", StringComparison.OrdinalIgnoreCase)) continue;
                    devices.Add(new PairedBud {Address = entry.Address, Name = entry.Name, Connected = entry.Connected != 0});
                } while (BluetoothFindNextDevice(handle, ref entry));
            }
            finally { BluetoothFindDeviceClose(handle); }
            devices.Sort((x, y) => y.Connected.CompareTo(x.Connected));
            return devices;
        }
    }
}

