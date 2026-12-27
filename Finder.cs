using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static WaveStudio.UI;

namespace WaveStudio
{
    internal sealed partial class Studio
    {
        const int SignalSeconds=8;
        bool ringPending,needStop;
        int ringingSide=-1;
        ulong ringAddress;
        DateTime stopAt;
        Task stopping;
        int ringCycle;
        bool SignalKnown => buds.FindLeft==true || buds.FindRight==true;
        void AskRing(int side)
        {
            if(!CanChange||needStop||SignalKnown||!buds.HasFind||link==null)return;
            var original=link;
            Confirm("Снимите оба наушника",
                (side==0?"Левый":"Правый")+" наушник подаст громкий сигнал. Убедитесь, что наушники не в ушах и не рядом с чужими ушами. Через 8 секунд приложение отправит команду остановки.",
                "Подать сигнал",()=>{if(original==link)StartRing(side);},"warning");
        }
        async void StartRing(int side)
        {
            if(link==null||!CanChange||needStop||SignalKnown||!buds.HasFind||buds.Id==null)return;
            if((side==0?buds.FindLeft:buds.FindRight)!=false)return;
            var owned=link;
            int cycle=++ringCycle;
            ringPending=needStop=true;
            ringAddress=buds.Id.Address;
            ringingSide=side;
            stopAt=DateTime.UtcNow.AddSeconds(SignalSeconds);
            RenderState();
            _=StopAfterDelay(cycle);
            try
            {
                await Task.Run(()=>owned.Set(Feature.Find,Protocol.Find(side==0,side==1),
                    h=>side==0?h.FindLeft==true:h.FindRight==true,lifetime.Token));
            }
            catch
            {
                if(cycle!=ringCycle)return;
                Notice("Наушники не подтвердили запуск сигнала. Отправляю команду остановки.",true);
                await StopRing();
            }
        }
        async Task StopAfterDelay(int cycle)
        {
            await Task.Delay(TimeSpan.FromSeconds(SignalSeconds));
            if(cycle==ringCycle && ringPending)await StopRing();
        }
        void TickSearch()
        {
            if(DateTime.UtcNow>=stopAt) _=StopRing();
            if(page==3)paintPage?.Invoke();
        }
        Task StopRing()
        {
            if(stopping!=null&&!stopping.IsCompleted)return stopping;
            stopping=SendStop();
            return stopping;
        }
        static bool Silence(Headset s) => s.HasFind && s.FindLeft!=true && s.FindRight!=true;
        async Task SendStop()
        {
            ringCycle++;
            var owned=link;
            if(owned==null || (ringAddress!=0 && buds.Id?.Address!=ringAddress))
            {
                if(needStop&&!shuttingDown) Notice("Нет связи с этой парой. Чтобы остановить сигнал, положите наушники в кейс.",true);
                ringPending=false;
                return;
            }
            bool success=false;
            using (var timeout=new CancellationTokenSource(7200))
            {
                for(int attemptNo=0;attemptNo<2 && owned.Alive && !success;attemptNo++)
                {
                    try
                    {
                        await Task.Run(()=>owned.Set(Feature.Find,Protocol.Find(false,false),Silence,timeout.Token));
                        success=true;
                    }
                    catch
                    {
                        if(!owned.Alive)break;
                        await Task.Delay(90);
                    }
                }
            }
            ringingSide=-1;
            ringPending=false;
            needStop=!success;
            if(success)ringAddress=0;
            if(owned==link)buds=owned.Snapshot;
            if(!shuttingDown)
            {
                if(!success)Notice("Остановка не подтверждена. Если слышите сигнал, положите наушники в кейс.",true);
                else Notice("Сигнал остановлен.");
                RenderState();
            }
        }

        FrameworkElement BuildFinder()
        {
            var row=Columns(-1,17,-1);
            var status=new TextBlock[2];
            var start=new Button[2];
            var pulseRings=new Grid[2];
            for(int n=0;n<2;n++)
            {
                int side=n;
                var panel=V();
                var art=new Grid { Height=207, ClipToBounds=true };
                var halo=new RadialGradientBrush(B("#705A361F").Color,B("#002A201C").Color){RadiusX=.46, RadiusY=.61};
                art.Background=halo;
                var rings=new Grid().AddTo(art);
                pulseRings[side]=rings;
                for(int i=0;i<3;i++)
                {
                    double size=138+33*i;
                    new Ellipse{Width=size,Height=size,Stroke=B(Orange),StrokeThickness=1.3,Opacity=1-i*.29}.AddTo(rings);
                }
                Photo("buds.png",141,side).AddTo(art);
                art.AddTo(panel);
                Txt(side==0?"Левый наушник":"Правый наушник",20,Text,true).Align(HorizontalAlignment.Center).M(0,7).AddTo(panel);
                status[side]=Txt("",14,Muted).Align(HorizontalAlignment.Center).M(0,7).AddTo(panel);
                start[side]=ActionButton("Подать сигнал",()=>{
                    if(ringPending||needStop||SignalKnown) _=StopRing();
                    else AskRing(side);
                },"volume",true,46).M(0,24).AddTo(panel);
                Plate(panel,20).AddTo(row,side*2);
            }
            var caution=V(Heading("warning","Перед поиском снимите наушники",17),
                Txt("Сигнал громкий. Запускайте его только вне ушей. Нажмите Esc для остановки. Если связь пропадёт, положите наушники в кейс.",14.5,Muted,false,true).M(0,11));
            var note=V(Heading("bluetooth","Поиск поблизости",17),
                Txt("Сигнал работает в пределах Bluetooth, пока наушник включён и находится вне кейса. Поиск на карте для этой модели недоступен.",14,Muted,false,true).M(0,9));
            paintPage=()=>{
                bool needsStop=ringPending||needStop||SignalKnown;
                int remaining=Math.Max(0,(int)Math.Ceiling((stopAt-DateTime.UtcNow).TotalSeconds));
                for(int i=0;i<2;i++)
                {
                    bool? reported=i==0?buds.FindLeft:buds.FindRight;
                    bool playing=reported==true||ringPending&&ringingSide==i;
                    bool available=ready && buds.HasFind && reported.HasValue;
                    int? charge=i==0?buds.Left:buds.Right;
                    var button=start[i];
                    status[i].Text=playing?"Идёт поиск":!available?"Недоступен":!charge.HasValue?"Проверьте подключение":"Заряд "+charge+"%";
                    status[i].Foreground=B(playing?Orange:Muted);
                    pulseRings[i].Opacity=playing?.87:.19;
                    button.IsEnabled=needsStop?ready:CanChange&&available&&charge.HasValue;
                    bool isStop=needsStop&&(playing||needStop&&!ringPending||ringingSide==-1);
                    if(needsStop&&!isStop)button.IsEnabled=false;
                    string text=isStop?(ringPending&&remaining>0?"Остановить  ·  "+remaining+" с":"Остановить"):"Подать сигнал";
                    button.Background=B(isStop?"#FF8A72":Bright);
                    button.Content=H(Glyphs.Icon(isStop?"stop":"volume",19,Dark,2).M(0,0,9),Txt(text,15,Dark,true));
                    System.Windows.Automation.AutomationProperties.SetName(button,text+(i==0?" слева":" справа"));
                }
            };
            return V(row,Box(caution,"#29211F",17,"#4B3228",18).M(0,16),Plate(note,18).M(0,16));
        }
    }
}

