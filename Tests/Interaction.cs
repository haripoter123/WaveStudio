using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;

namespace WaveStudio
{
    internal sealed partial class Studio
    {
        static IEnumerable<Button> Buttons(DependencyObject parent)
        {
            if(parent is Button button)yield return button;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
                foreach(var child in Buttons(VisualTreeHelper.GetChild(parent,i)))yield return child;
        }
        void LayoutForTests()
        {
            Root.Measure(new Size(1150,746));Root.Arrange(new Rect(0,0,1150,746));Root.UpdateLayout();
        }
        void Click(string name,int occurrence=0)
        {
            LayoutForTests();
            var area=closeDialog!=null?overlay:frame as DependencyObject;
            var buttons=Buttons(area).Where(b=>b.IsEnabled&&AutomationProperties.GetName(b).StartsWith(name,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(occurrence>=buttons.Length)throw new Exception("Missing button "+name+" / "+string.Join(", ",Buttons(area).Where(b=>b.IsEnabled).Select(b=>AutomationProperties.GetName(b))));
            buttons[occurrence].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        async Task WaitFor(Func<bool> predicate,string what,int ms=4000)
        {
            var timer=Stopwatch.StartNew();
            while(!predicate()&&timer.ElapsedMilliseconds<ms) await Task.Delay(16);
            if(!predicate())throw new Exception("Timed out: "+what);
            Console.WriteLine("OK: "+what);
        }
        static void Require(bool condition,string what)
        {
            if(!condition)throw new Exception("FAIL "+what);
            Console.WriteLine("OK: "+what);
        }
        internal async Task TestButtons()
        {
            if(!inTest)throw new InvalidOperationException();
            using(var peer=new Fixture())
            using(var client=new Session(peer))
            {
                peer.Emit(Fixture.Info);
                await client.Verify(new[]{Fixture.Address},lifetime.Token);
                await client.Refresh(lifetime.Token);
                link=client;
                link.Changed+=s=>Dispatcher.BeginInvoke(new Action(()=>{buds=client.Snapshot;if(!busy)RenderState();}));
                buds=client.Snapshot;
                ready=true;simulatedAudio=false;simulatedLevel=0;
                RenderState();LayoutForTests();
                Require(peer.Writes==0,"no startup setting writes");
                Click("Ambient Aware");
                await WaitFor(()=>!busy&&buds.Ambient==1,"ambient choice");
                Click("TalkThru");
                await WaitFor(()=>!busy&&buds.Ambient==2,"talk through");
                Click("Выкл.");
                await WaitFor(()=>!busy&&buds.Ambient==0,"ambient off");
                Click("Высокий");
                await WaitFor(()=>!busy&&buds.VoiceLevel==3,"voice level");
                Click("VoiceAware");
                await WaitFor(()=>!busy&&buds.VoiceOn==false,"voice toggle");
                Click("Видео");
                Require(closeDialog!=null&&buds.Smart==1,"smart switch awaits consent");
                Click("Отмена");
                Require(closeDialog==null&&buds.Smart==1,"smart dialog cancels");
                Click("Видео");Click("Переключить");
                await WaitFor(()=>!busy&&buds.Smart==2,"video switch");
                Click("Эквалайзер");
                Click("Extreme Bass");
                Require(draft.Category==9&&buds.Eq.Category==0,"EQ staged");
                Click("Отменить");
                Require(draft==null&&buds.Eq.Category==0,"EQ can be discarded");
                Click("Jazz");Click("Применить");
                await WaitFor(()=>!busy&&draft==null&&buds.Eq.Category==1,"EQ applied");
                Click("Выровнять");Click("Применить");
                await WaitFor(()=>!busy&&buds.Eq.Category==0xe6,"custom EQ applied");
                Click("Жесты");Click("Воспроизведение");Click("Громкость");Click("Применить");
                await WaitFor(()=>!busy&&GestureIndex(buds.Gestures[0])==2,"left preset");
                Click("Два касания",1);Click("Пуск");Click("Применить");
                await WaitFor(()=>!busy&&buds.Gestures[1][1]==8&&buds.Gestures[0][1]==2,"single right gesture");
                Click("Настройки");
                Click("Голосовые подсказки");await WaitFor(()=>!busy&&buds.Prompts==true,"voice prompt");
                Click("Ограничение громкости");await WaitFor(()=>!busy&&buds.Limit==true,"limiter");
                Click("Ограничение громкости");Require(closeDialog!=null&&buds.Limit==true,"limiter off confirmation");
                Click("Отмена");
                Click("2 часа");await WaitFor(()=>!busy&&buds.AutoOff==true&&buds.Minutes==120,"automatic standby timer");
                Click("Показать");await WaitFor(()=>!busy&&serialShown,"serial fetched on demand");
                Click("Найти наушники");
                int before=peer.Writes;
                Click("Подать сигнал слева");
                Require(closeDialog!=null&&peer.Writes==before,"finder warning before any writes");
                Click("Отмена");
                Require(peer.Writes==before&&!ringPending,"cancel finder");
                Click("Подать сигнал справа");Click("Подать сигнал");
                await WaitFor(()=>buds.FindRight==true&&buds.FindLeft==false,"right signal only");
                Click("Остановить");
                await WaitFor(()=>!ringPending&&!needStop&&!SignalKnown,"manual stop");
                Click("Подать сигнал слева");Click("Подать сигнал");
                await WaitFor(()=>buds.FindLeft==true&&buds.FindRight==false,"left signal only");
                Click("Справка");await WaitFor(()=>!ringPending&&!needStop&&!SignalKnown,"navigation stops signal");
                Click("Найти наушники");Click("Подать сигнал слева");Click("Подать сигнал");
                var timer=Stopwatch.StartNew();
                await WaitFor(()=>!ringPending&&!needStop&&!SignalKnown,"8 second timeout",11000);
                Require(timer.ElapsedMilliseconds>7600&&timer.ElapsedMilliseconds<11000,"timer duration "+timer.ElapsedMilliseconds+" ms");
                Click("Обзор");Click("Выключить наушники");
                Require(closeDialog!=null&&client.Alive,"power confirmation");
                Click("Отмена");Require(client.Alive,"cancel power");
                Require(peer.MaxDepth==1,"UI serialized BLE requests");
                await client.Close();
            }
        }
    }
    internal static class Interaction
    {
        [STAThread] public static int Main()
        {
            int result=1;
            var app=Program.Initialize();
            app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            app.Startup+=async (s,e)=>{
                try{
                    var studio=new Studio(true);
                    await studio.TestButtons();
                    Console.WriteLine("PASS: button tests with synthetic peer, no Bluetooth or audio changes.");
                    result=0;
                }catch(Exception ex){Console.WriteLine(ex);}
                finally{app.Shutdown(result);}
            };
            app.Run();
            return result;
        }
    }
}

