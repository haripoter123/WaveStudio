using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WaveStudio
{
    internal sealed partial class Studio
    {
        internal void Install(Headset state, bool live)
        {
            ready=state!=null;
            buds=state??new Headset();
            if(live)stereo.Poll();
            else {simulatedAudio=ready;simulatedLevel=69;}
            if(!ready)failure="Нет сигнала управления. Достаньте наушники из кейса и закройте JBL Headphones на телефоне.";
            RenderState();
        }
        internal void Snap(string name,int w,int h,string dir,double scale=1)
        {
            Root.Measure(new Size(w,h));
            Root.Arrange(new Rect(0,0,w,h));
            Root.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(w*scale),(int)Math.Ceiling(h*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            bmp.Render(Root);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create(Path.Combine(dir,name+".png")))png.Save(stream);
            Console.WriteLine(name+" "+w+"x"+h+" page="+page+" scroll="+viewport.ScrollableHeight+" height="+pageSlot.ActualHeight);
        }
        internal void Screens(string dir,bool live)
        {
            if(live)
            {
                Snap("live",1150,746,dir);
                Snap("live-2x",1150,746,dir,2);
                Navigate(2);
                Snap("live-gestures",1150,746,dir);
                Navigate(4);
                Snap("live-device",1150,746,dir);
                stereo.Dispose();
                return;
            }
            for(int i=0;i<6;i++)
            {
                Navigate(i);if(i==1)Edit(EqCurve.Presets[1]);
                Snap("page-"+i,1150,746,dir);
                Snap("narrow-"+i,932,660,dir);
                Snap("compact-"+i,795,602,dir);
                if(i==1) {SaveProfile();Snap("profile",1150,746,dir);Dismiss();}
                if(i==2) {PickAction(0,1);Snap("action",1150,746,dir);Dismiss();}
            }
            Navigate(0);buds.Ambient=2;buds.Left=17;buds.Right=null;buds.VoiceOn=false;buds.Smart=2;RenderState();
            Snap("variant",1150,746,dir);
            RequestSmart(1);Snap("warning",1150,746,dir);Dismiss();
            Install(null,false);Snap("offline",1150,746,dir);
            Navigate(1);Snap("editor-offline",1150,746,dir);
        }
    }

    internal static class QA
    {
        [STAThread] public static int Main(string[] args)
        {
            try
            {
                string dir=Path.GetFullPath(args.Length>0?args[0]:"qa");
                Directory.CreateDirectory(dir);
                bool live=args.Length>1 && args[1]=="--device";
                var app=Program.Initialize();
                var win=new Studio(true);
                Headset data;
                if(!live) data=Fixture.Example();
                else
                {
                    data=Task.Run(async ()=>{
                        using(var cts=new CancellationTokenSource(45000))
                        using(var session=await Session.Connect(Console.WriteLine,cts.Token))
                        {
                            var value=session.Snapshot;
                            await session.Close();return value;
                        }
                    }).GetAwaiter().GetResult();
                }
                win.Install(data,live);
                win.Screens(dir,live);
                return 0;
            }
            catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}

