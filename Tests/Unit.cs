using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WaveStudio
{
    internal static class Unit
    {
        static int passed;
        static void Ok(bool condition, string name)
        {
            if(!condition)throw new Exception("FAIL "+name);
            passed++;
        }
        static void Wire(byte[] bytes, string expected, string name)
        {
            Ok(bytes.SequenceEqual(Fixture.Hex(expected)),name+": "+BitConverter.ToString(bytes));
        }
        static void Throws<T>(Action fn, string name) where T:Exception
        {
            try {fn();}catch(T){Ok(true,name);return;}
            throw new Exception("FAIL expected exception: "+name);
        }
        static async Task Fails<T>(Func<Task> fn,string name)where T:Exception
        {
            try{await fn();}catch(T){Ok(true,name);return;}
            throw new Exception("FAIL expected async error: "+name);
        }

        static void PacketChecks()
        {
            var sample=Fixture.Example();
            Ok(sample.Id.Address==Fixture.Address&&sample.Id.Firmware=="5.9.0"&&sample.Id.Side=="L","identity");
            Ok(sample.Left==100&&sample.Right==100&&!sample.ChargingLeft&&!sample.ChargingRight,"battery");
            Ok(sample.Ambient==0&&sample.Smart==1,"ambient and smart");
            Ok(sample.VoiceOn==true&&sample.VoiceLevel==2,"voice");
            Ok(sample.Prompts==false&&sample.Limit==false&&sample.AutoOff==false&&sample.Minutes==30,"settings");
            Ok(sample.HasFind&&sample.FindLeft==false&&sample.FindRight==false,"find");
            Ok(sample.Gestures[0].SequenceEqual(Protocol.GesturePresets[0])&&sample.Gestures[1].SequenceEqual(Protocol.GesturePresets[1]),"gestures");
            Ok(sample.Serial=="TEST123456789ABC","serial");
            Ok(sample.Eq.Category==0&&sample.Factory.Length==9,"equalizer");
            Ok(Protocol.IsOurAdvertisement(Fixture.Hex("DF FD 90 20 00")),"Wave advert");
            Ok(!Protocol.IsOurAdvertisement(Fixture.Hex("DF FD 91 20 00")),"Wave Beam excluded");
            Ok(!Protocol.IsOurAdvertisement(Fixture.Hex("DF FD 90")),"short advert");
            var other=(byte[])Fixture.Info.Clone();other[19]=0x91;
            Ok(Protocol.Kind(Frame.Read(other))==null,"wrong PID");
            other=(byte[])Fixture.Info.Clone();other[3]=0x20;
            Ok(Protocol.Kind(Frame.Read(other))==null,"wrong identity");
            sample.Apply(Frame.Read(Fixture.Hex("AA 25 05 01 00 00 FF A3")));
            Ok(sample.Left==null&&sample.Right==35&&sample.ChargingRight,"missing bud and charging flag");
            sample.Apply(Frame.Read(Fixture.Hex("AA 25 05 01 00 00 65 00")));
            Ok(sample.Left==null&&sample.Right==0,"invalid vs empty");
            foreach(var f in new Fixture().reports.Values)
            {
                for(int i=0;i<f.Length;i++)Ok(Frame.Read(f.Take(i).ToArray())==null,"reject partial frame");
                var tooLong=f.Concat(new byte[1]).ToArray();
                Ok(Frame.Read(tooLong)==null,"reject trailing garbage");
            }
            var random=new Random(2090);
            for(int pass=0;pass<25000;pass++)
            {
                byte[] data=new byte[random.Next(0,170)];
                random.NextBytes(data);
                byte[] ids={0,0x12,0x22,0x23,0x25,0x77,0x83,0x91,0x93,0x94,0x98,0xA2,0xA5};
                var frame=new Frame(ids[random.Next(ids.Length)],data);
                new Headset().Apply(frame);
                if(data.Length>3){data[0]=0xAA;data[2]=(byte)(data.Length-3);}
                var decoded=Frame.Read(data);
                if(decoded!=null)new Headset().Apply(decoded);
            }
            Console.WriteLine("Decode, bounds, model identity and 25,000 malformed/unknown packet cases OK");
            Wire(Protocol.Ambient(0),"AA 91 01 13","ambient off");
            Wire(Protocol.Ambient(1),"AA 91 07 10 01 00 02 01 03 00","ambient aware");
            Wire(Protocol.Ambient(2),"AA 91 07 10 01 00 02 00 03 01","talkthru");
            Wire(Protocol.Smart(0),"AA 81 08 C5 00 2E 00 18 01 FF FF","smart off");
            Wire(Protocol.Smart(1),"AA 81 08 00 01 2E 00 18 01 FF FF","smart music");
            Wire(Protocol.Smart(2),"AA 81 08 C5 00 2E 00 78 00 FF FF","smart video");
            Wire(Protocol.Voice(true,3),"AA 98 03 00 03 01","voice high");
            Wire(Protocol.Voice(false,1),"AA 98 03 00 01 00","voice off");
            Wire(Protocol.Gesture(0,Protocol.GesturePresets[0]),"AA 77 09 00 06 08 0C A1 07 05 08 06","left playback");
            Wire(Protocol.Gesture(1,Protocol.GesturePresets[1]),"AA 77 09 00 09 0D 0E A1 0A 04 0B 00","right ambient");
            Wire(Protocol.AutoOff(true,60),"AA 33 03 01 3C 00","auto off");
            Wire(Protocol.AutoOff(false,30),"AA 33 03 00 1E 00","disable auto off");
            Wire(Protocol.Prompts(true),"AA 93 02 03 01","prompts");
            Wire(Protocol.Limiter(true),"AA A5 03 00 01 01","limiter");
            Wire(Protocol.Find(true,false),"AA 23 03 00 01 00","find left");
            Wire(Protocol.Find(false,true),"AA 23 03 00 00 01","find right");
            Wire(Protocol.Find(false,false),"AA 23 03 00 00 00","stop");
            Wire(Protocol.PowerOff(),"AA 97 00","power");
            Throws<ArgumentOutOfRangeException>(()=>Protocol.Voice(true,4),"voice bound");
            Throws<ArgumentOutOfRangeException>(()=>Protocol.Ambient(-1),"ambient bound");
            Throws<ArgumentOutOfRangeException>(()=>Protocol.Smart(3),"smart bound");
            Throws<ArgumentException>(()=>Protocol.Gesture(0,new byte[]{7,0,0,0}),"unknown gesture");
            Throws<ArgumentOutOfRangeException>(()=>Protocol.AutoOff(true,1000),"timeout bound");
            Ok(StereoVolume.Matches("Наушники (JBL WAVE BUDS Stereo)"),"stereo");
            Ok(!StereoVolume.Matches("Гарнитура (JBL WAVE BUDS Hands-Free AG Audio)"),"no HFP");
            Ok(!StereoVolume.Matches("Headphones JBL Wave Buds 2 Stereo"),"no gen 2");
            Ok(!StereoVolume.Matches("JBL WAVE BUDS-LE"),"no LE endpoint");
            Ok(!StereoVolume.Matches("Laptop speakers"),"no speakers");
            Console.WriteLine("Wire formats, invalid settings and audio targeting OK");
        }

        static void EqChecks()
        {
            var factory=Fixture.Example().Factory;
            var flat=EqCurve.Presets[0].Command(null);
            flat[4]=2;
            Ok(flat.SequenceEqual(Fixture.Flat),"flat EQ exact wire image");
            foreach(var item in EqCurve.Presets)
            {
                var message=item.Command(null);
                Ok(message.Length==120&&message[0]==0xAA&&message[1]==0xA2&&message[2]==116&&message[3]==0&&message[4]==0&&message[5]==item.Category,"2-byte EQ length and category");
                Ok(Math.Abs(EqCurve.Calibrate(item.Gains,factory)-item.Calibration)<.06,"calibration within .06 dB "+item.Title);
                message[4]=2;
                Ok(EqCurve.FromPayload(Frame.Read(message).Data).SameAs(item),"round trip "+item.Title);
            }
            var user=EqCurve.Custom(new float[]{7.5f,6,4,2,0,-1,-2.5f,0,3,8});
            var cmd=user.Command(factory);
            Ok(Math.Abs(BitConverter.ToSingle(cmd,6)-9.64755)<.001,"calibration for varied gains");
            cmd[4]=2;
            Ok(user.SameAs(EqCurve.FromPayload(Frame.Read(cmd).Data)),"custom round trip");
            var negative=EqCurve.Custom(Enumerable.Repeat(-8f,10).ToArray()).Command(factory);
            Ok(BitConverter.ToSingle(negative,6)>=0,"nonnegative headroom");
            Throws<InvalidOperationException>(()=>user.Command(null),"no uncalibrated custom EQ");
            Throws<ArgumentException>(()=>EqCurve.Custom(Enumerable.Repeat(float.NaN,10).ToArray()),"no NaN");
            Throws<ArgumentException>(()=>EqCurve.Custom(Enumerable.Repeat(8.5f,10).ToArray()),"upper limit");
            Throws<ArgumentException>(()=>EqCurve.Custom(Enumerable.Repeat(-8.5f,10).ToArray()),"lower limit");
            var bad=(byte[])Fixture.Flat.Clone();bad[25]=0;
            bad[28]=0;
            Ok(EqCurve.FromPayload(Frame.Read(bad).Data)==null,"unexpected band frequency rejected");
            Console.WriteLine("EQ curves, filter math, presets, headroom and range OK");
        }

        static void FileChecks()
        {
            var dir=Path.Combine(Environment.CurrentDirectory,"ProfileTest-"+Guid.NewGuid().ToString("N"));
            var file=Path.Combine(dir,"p.txt");
            try
            {
                var list=new Profiles(file);
                list.Load();Ok(list.Items.Count==0,"empty library");
                list.Save("  Мой бас  ",EqCurve.Presets[3].Gains);
                list.Save("Сцена 🎧",EqCurve.Presets[1].Gains);
                list.Save("МОЙ БАС",EqCurve.Presets[4].Gains);
                list.Load();
                Ok(list.Items.Count==2&&list.Items[0].Gains.SequenceEqual(EqCurve.Presets[4].Gains),"replace existing");
                Ok(list.Items[1].Title=="Сцена 🎧","Unicode");
                Throws<ArgumentException>(()=>list.Save("x\ty",new float[10]),"invalid label");
                File.AppendAllText(file,"invalid\t0\t0\t0\t0\t0\t0\t0\t0\t0\t999\n");
                list.Load();Ok(list.Items.Count==2,"malformed file");
                list.Remove(list.Items[0]); list.Load();Ok(list.Items.Count==1,"delete one item");
            }
            finally {if(File.Exists(file))File.Delete(file);if(Directory.Exists(dir))Directory.Delete(dir);}
            Console.WriteLine("Profile storage, UTF-8, replacement, deletion and damaged inputs OK");
        }

        static async Task Integration()
        {
            var token=CancellationToken.None;
            using(var peer=new Fixture())
            using(var session=new Session(peer))
            {
                peer.Emit(Fixture.Info);
                Ok(!await session.Verify(new ulong[]{5},token),"unpaired refused");
                await Fails<LinkError>(()=>session.Set(Feature.Voice,Protocol.Voice(true,1),_=>true,token),"unpaired write refused");
                Ok(peer.Calls.Count==0,"no packets to a different pair");
            }
            using(var peer=new Fixture())
            using(var session=new Session(peer))
            {
                peer.Emit(Fixture.Info);
                Ok(await session.Verify(new[]{Fixture.Address},token),"paired accepted");
                await session.Refresh(token);
                Ok(peer.Calls.Count==11&&peer.Writes==0,"no writes on connect");
                var s=session.Snapshot;
                Ok(s.Gestures[0]!=null&&s.Gestures[1]!=null&&s.Eq!=null&&s.Factory!=null&&s.Serial==null,"loaded all nonprivate properties");
                await session.Read(Feature.Serial,token);
                Ok(session.Snapshot.Serial=="TEST123456789ABC","serial opt in");
                foreach(int mode in new[]{1,2,0})await session.Set(Feature.Ambient,Protocol.Ambient(mode),x=>x.Ambient==mode,token);
                foreach(int mode in new[]{0,2,1})await session.Set(Feature.Smart,Protocol.Smart(mode),x=>x.Smart==mode,token);
                foreach(int v in new[]{1,2,3,0})await session.Set(Feature.Voice,Protocol.Voice(v>0,Math.Max(1,v)),x=>x.VoiceOn==(v>0)&&x.VoiceLevel==Math.Max(1,v),token);
                foreach(bool state in new[]{true,false})
                {
                    await session.Set(Feature.Prompts,Protocol.Prompts(state),x=>x.Prompts==state,token);
                    await session.Set(Feature.Limit,Protocol.Limiter(state),x=>x.Limit==state,token);
                    foreach(int t in new[]{30,60,120})await session.Set(Feature.AutoOff,Protocol.AutoOff(state,t),x=>x.AutoOff==state&&x.Minutes==t,token);
                }
                foreach(int side in new[]{0,1})
                {
                    var before=session.Snapshot.Gestures[1-side];
                    foreach(var template in Protocol.GesturePresets.Concat(new[]{new byte[]{1,5,4,0xA1}}))
                        await session.Set(Feature.Gestures,Protocol.Gesture(side,template),x=>x.Gestures[side].SequenceEqual(template),token);
                    Ok(before.SequenceEqual(session.Snapshot.Gestures[1-side]),"other side unchanged");
                }
                foreach(var eq in EqCurve.Presets.Concat(new[]{EqCurve.Custom(new float[]{3,4,2.5f,0,1,2,-2,5,6,0})}))
                    await session.Set(Feature.Eq,eq.Command(s.Factory),x=>eq.SameAs(x.Eq),token);
                foreach(int side in new[]{0,-1,1,-1})
                    await session.Set(Feature.Find,Protocol.Find(side==0,side==1),x=>x.FindLeft==(side==0)&&x.FindRight==(side==1),token);
                Ok(session.Snapshot.FindLeft==false&&session.Snapshot.FindRight==false,"stop acknowledged");
                peer.Ignore=true;
                await Fails<LinkError>(()=>session.Set(Feature.Limit,Protocol.Limiter(true),x=>x.Limit==true,token),"do not trust provisional echo");
                Ok(session.Snapshot.Limit==false,"readback reverses refused change");
                peer.Ignore=false;
                peer.Refuse=true;
                await Fails<Unsupported>(()=>session.Set(Feature.Prompts,Protocol.Prompts(true),x=>x.Prompts==true,token),"unsupported ack");
                peer.Refuse=false;
                peer.Delay=8;
                await Task.WhenAll(Enumerable.Range(0,20).Select(_=>session.Read(Feature.Battery,token)));
                Ok(peer.MaxDepth==1,"only one request at a time");
                var cts=new CancellationTokenSource();cts.Cancel();
                await Fails<OperationCanceledException>(()=>session.Read(Feature.Voice,cts.Token),"cancellation");
                await session.PowerOff(token);
                Ok(session.Lost.IsCompleted&&!session.Alive,"power off detects loss");
                Console.WriteLine("Test peer accepted "+peer.Writes+" setting requests, including intentional rejection cases, only in memory.");
            }
            using(var peer=new Fixture())
            using(var session=new Session(peer))
            {
                peer.Emit(Fixture.Info);
                await session.Verify(new[]{Fixture.Address},token);
                var second=(byte[])Fixture.Info.Clone();second[23]++;
                peer.Emit(second);
                Ok(!session.Alive,"identity swap disconnects");
            }
        }

        [MTAThread] public static int Main()
        {
            try
            {
                PacketChecks();EqChecks();FileChecks();Integration().GetAwaiter().GetResult();
                Console.WriteLine("PASS: "+passed+" checks, with no radio or audio access.");return 0;
            }
            catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}

