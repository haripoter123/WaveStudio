using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace WaveStudio
{
    // Read-only integration check. It does not request the serial number.
    internal static class DeviceRead
    {
        [MTAThread] public static int Main()
        {
            try { Test().GetAwaiter().GetResult(); return 0; }
            catch (Exception e) { Console.WriteLine(e); return 1; }
        }

        static async Task Test()
        {
            var watch = Stopwatch.StartNew();
            using (var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(50)))
            using (var session = await Session.Connect(p => Console.WriteLine(watch.ElapsedMilliseconds+" ms  "+p), lifetime.Token))
            {
                var s = session.Snapshot;
                Console.WriteLine("Verified Wave Buds  FW "+s.Id.Firmware+"  bud "+s.Id.Side);
                Console.WriteLine($"Battery L={s.Left} R={s.Right}  Ambient={s.Ambient} Smart={s.Smart} Voice={s.VoiceOn}/{s.VoiceLevel}");
                Console.WriteLine($"Prompts={s.Prompts} Limiter={s.Limit} AutoOff={s.AutoOff} Minutes={s.Minutes} Ring={s.FindLeft}/{s.FindRight}");
                Console.WriteLine("EQ="+s.Eq?.Title+"  Factory filters="+s.Factory?.Length);
                for (int i=0;i<2;i++) Console.WriteLine((i==0?"L":"R")+" gestures "+(s.Gestures[i]==null?"n/a":BitConverter.ToString(s.Gestures[i])));
                if(s.Factory!=null) Console.WriteLine("Custom curve headroom: "+EqCurve.Calibrate(new float[]{7.5f,6,4,2,0,-1,-2.5f,0,3,8},s.Factory));
                Console.WriteLine("Connected="+session.Alive+" time="+watch.ElapsedMilliseconds+" ms");
                await session.Close();
            }
        }
    }
}

