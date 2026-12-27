using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WaveStudio
{
    // In-memory test peer. All IDs and the serial below are synthetic.
    // The test project is excluded from the distributable binary.
    internal sealed class Fixture : IChannel
    {
        internal const ulong Address = 0x665544332211;
        internal static byte[] Hex(string hex)
        {
            return hex.Replace("-"," ").Split(new[]{' ','\n','\r','\t'},StringSplitOptions.RemoveEmptyEntries).Select(s=>Convert.ToByte(s,16)).ToArray();
        }
        internal static readonly byte[] Info=Hex("AA 12 24 4A 42 4C 20 57 41 56 45 20 42 55 44 53 2D 4C 00 90 20 00 64 11 22 33 44 55 66 05 09 00 64 64 64 00 AB 10 01");
        internal static readonly byte[] Factory = Hex(@"AA A2 74 00 04 CA 00 00 00 00 00 9A 99 99 BF 9A 99 99 BF 09
            01 00 00 00 3F 00 00 A0 41 0A 01 00 00 00 C0 00 00 C8 42 05
            01 00 00 30 C1 00 00 7A 43 04 01 00 00 C0 BF 00 00 7A 44 04
            01 00 00 28 C1 00 E0 DD 45 1B 01 00 00 00 C0 00 00 7A 45 17
            01 00 00 20 C0 00 28 20 46 19 01 00 00 00 C0 00 F0 52 46 1E
            01 CD CC 4C 3F 00 00 20 42 0A 00 00 00 00 00 00 00 00 00 00");
        internal static readonly byte[] Flat = Hex(@"AA A2 74 00 02 00 00 00 00 00 30 00 00 00 00 00 00 00 00 0A
            01 00 00 00 00 00 00 00 42 01 01 00 00 00 00 00 00 80 42 01
            01 00 00 00 00 00 00 FA 42 01 01 00 00 00 00 00 00 7A 43 01
            01 00 00 00 00 00 00 FA 43 01 01 00 00 00 00 00 00 7A 44 01
            01 00 00 00 00 00 00 FA 44 01 01 00 00 00 00 00 00 7A 45 01
            01 00 00 00 00 00 00 FA 45 01 01 00 00 00 00 00 00 7A 46 01");
        internal readonly Dictionary<string,byte[]> reports = new Dictionary<string,byte[]> {
            {"AA-11-00",Info},
            {"AA-25-01-00",Hex("AA 25 0D 01 00 00 64 64 FF FF 64 00 AB 10 FF FF")},
            {"AA-91-01-11",Hex("AA 91 07 12 01 00 02 00 03 00")},
            {"AA-98-01-01",Hex("AA 98 03 02 02 01")},
            {"AA-82-00",Hex("AA 83 08 00 01 2E 00 18 01 FF FF")},
            {"AA-77-02-01-FF",Hex("AA 77 11 02 06 08 07 05 08 06 0C A1 09 0D 0A 04 0B 00 0E A1")},
            {"AA-93-01-04",Hex("AA 93 02 05 00")},
            {"AA-A5-01-01",Hex("AA A5 03 02 01 00")},
            {"AA-21-01-30",Hex("AA 22 0D 30 00 00 FF 99 00 01 00 00 01 00 1E 00")},
            {"AA-23-01-01",Hex("AA 23 03 02 00 00")},
            {"AA-A2-02-01-FF",Flat},
            {"AA-A2-02-01-CA",Factory},
            {"AA-94-01-01",Hex("AA 94 11 02").Concat(Encoding.ASCII.GetBytes("TEST123456789ABC")).ToArray()}
        };
        internal static Headset Example()
        {
            var h=new Headset();
            foreach(var bytes in new Fixture().reports.Values)
                if(!h.Apply(Frame.Read(bytes))) throw new Exception("Fixture rejected "+bytes[1].ToString("X2"));
            return h;
        }
        internal readonly List<string> Calls=new List<string>();
        internal bool Refuse=false, Ignore=false;
        internal int Writes=0;
        internal int Delay=0;
        int depth;
        internal int MaxDepth;
        public event Action<Frame> Received;
        public event Action Disconnected;
        public bool Connected{get;private set;}=true;
        internal void Emit(byte[] bytes) => Received?.Invoke(Frame.Read(bytes));
        public async Task Send(byte[] message,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if(!Connected)throw new InvalidOperationException();
            MaxDepth=Math.Max(MaxDepth,Interlocked.Increment(ref depth));
            try
            {
                if(Delay!=0)await Task.Delay(Delay,token);
                var q=BitConverter.ToString(message);
                Calls.Add(q);
                if(reports.TryGetValue(q,out var answer))
                {Emit(answer);if(message[1]==0x23) Emit(Hex("AA 00 02 23 00"));return;}
                Writes++;
                if(Refuse){Emit(new byte[]{0xaa,0,2,message[1],1});return;}
                string key;
                var changed=(byte[])message.Clone();
                switch(message[1])
                {
                    case 0x91:
                        key="AA-91-01-11";
                        if(message[3]==0x13)changed=Hex("AA 91 07 12 01 00 02 00 03 00");
                        else if(message.Length==10 && message[3]==0x10)changed[3]=0x12;
                        else throw new Exception("Bad ambient");
                        break;
                    case 0x81:key="AA-82-00";changed[1]=0x83;break;
                    case 0x98:key="AA-98-01-01";changed[3]=2;break;
                    case 0x93:key="AA-93-01-04";changed[3]=5;break;
                    case 0xA5:key="AA-A5-01-01";changed[3]=2;break;
                    case 0x23:key="AA-23-01-01";changed[3]=2;break;
                    case 0xA2:key="AA-A2-02-01-FF";changed[4]=2;break;
                    case 0x33:
                        key="AA-21-01-30";
                        changed=(byte[])reports[key].Clone();
                        Array.Copy(message,3,changed,13,3);
                        if(!Ignore)reports[key]=changed;
                        Emit(Hex("AA 00 02 33 00")); return;
                    case 0x77:
                        key="AA-77-02-01-FF";
                        changed[3]=2;
                        for(int i=4;i<12;i+=2)
                        for(int j=4;j<20;j+=2)
                            if(message[i]==reports[key][j]&&!Ignore)reports[key][j+1]=message[i+1];
                        Emit(changed);return;
                    case 0x97:Dispose();return;
                    default:throw new Exception("No emulation for "+q);
                }
                if(!Ignore)reports[key]=changed;
                Emit(changed);
                if(message[1]==0x23)Emit(Hex("AA 00 02 23 00"));
                if(message[1]==0x98)Emit(Hex("AA 9B 03 02 01 00"));
            }
            finally{Interlocked.Decrement(ref depth);}
        }
        public void Dispose(){if(!Connected)return;Connected=false;Disconnected?.Invoke();}
        public Task Close(){Dispose();return Task.CompletedTask;}
    }
}

