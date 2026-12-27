using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using static WaveStudio.UI;

namespace WaveStudio
{
    internal sealed partial class Studio
    {
        bool serialShown;

        async void ShowSerial()
        {
            if(!CanChange||link==null)return;
            if(serialShown||!String.IsNullOrEmpty(buds.Serial))
            {serialShown=!serialShown;paintPage?.Invoke();return;}
            var owned=link;
            busy=true;RenderState();
            try
            {
                await Task.Run(()=>owned.Read(Feature.Serial,lifetime.Token));
                if(owned==link)
                {
                    buds=owned.Snapshot;
                    serialShown=!String.IsNullOrWhiteSpace(buds.Serial);
                }
            }
            catch { Notice("Серийный номер недоступен.",true); }
            finally {busy=false;if(!shuttingDown)RenderState();}
        }

        static Grid Setting(string symbol, string title, string description, FrameworkElement trailing)
        {
            var row=Columns(43,-1,0);
            Glyphs.Icon(symbol,22,Orange).Align(HorizontalAlignment.Left).AddTo(row);
            V(Txt(title,16,Text,true),Txt(description,14,Muted,false,true).M(0,5))
                .Align(HorizontalAlignment.Stretch).M(0,0,13).AddTo(row,1);
            trailing.Align(HorizontalAlignment.Right).AddTo(row,2);
            return row;
        }

        FrameworkElement BuildSettings()
        {
            serialShown=false;
            var device=Columns(-1,218);
            device.Height=173;
            device.ClipToBounds=true;
            var version=Txt("Прошивка  —",14.5,Muted);
            var serial=Txt("Серийный номер",14.5,Muted);
            var show=ActionButton("Показать",ShowSerial,null,false,33).M(12,0);
            var heading=Txt("JBL Wave Buds",25,Text,true);
            V(heading,version.M(0,10),H(serial,show).M(0,10)).M(26,0,0).Align(HorizontalAlignment.Stretch).AddTo(device);
            var glow=new RadialGradientBrush(B("#AB984728").Color,B("#00322120").Color);
            glow.RadiusX=.55;glow.RadiusY=.67;
            var photo=new Grid {Background=glow}.M(-53,-16,-10,-16).AddTo(device,1);
            Photo("case.png",205).M(0,0,6).AddTo(photo);
            var deviceBox=Box(device,Card,18,Edge);

            var voice=Toggle("Голосовые подсказки",()=>{
                if(!CanChange||!buds.Prompts.HasValue)return;
                bool on=buds.Prompts!=true;
                _=Change(Feature.Prompts,Protocol.Prompts(on),s=>s.Prompts==on);
            });
            var limiter=Toggle("Ограничение громкости",()=>{
                if(!CanChange||!buds.Limit.HasValue)return;
                bool on=buds.Limit!=true;
                if(!on)
                    Confirm("Отключить ограничение?","После отключения наушники могут звучать громче. Перед продолжением уменьшите громкость воспроизведения.",
                        "Отключить",()=>{_=Change(Feature.Limit,Protocol.Limiter(false),s=>s.Limit==false);},"shield");
                else _=Change(Feature.Limit,Protocol.Limiter(true),s=>s.Limit==true);
            });
            var timeOptions=new[]{0,30,60,120};
            var timer=new Segments(new[]{"Выкл.","30 мин","1 час","2 часа"},index=>{
                if(!CanChange||!buds.AutoOff.HasValue)return;
                bool enabled=index!=0;
                int minutes=enabled?timeOptions[index]:buds.Minutes.GetValueOrDefault(30);
                if(minutes<1||minutes>240)minutes=30;
                if(buds.AutoOff==enabled&&(!enabled||buds.Minutes==minutes))return;
                _=Change(Feature.AutoOff,Protocol.AutoOff(enabled,minutes),s=>s.AutoOff==enabled&&(!enabled||s.Minutes==minutes));
            });
            timer.Root.Width=314;
            var prefs=V(
                Setting("bell","Голосовые подсказки","Озвучивать состояние наушников.",voice).M(0,3,0,20),
                Rule(),
                Setting("shield","Ограничение громкости","Ограничить максимальную громкость наушников.",limiter).M(0,20,0,20),
                Rule(),
                Setting("time","Автовыключение","Период бездействия до выключения.",timer.Root).M(0,20,0,3));
            var pause=ActionButton("Отключить",PauseControls,null,false);
            var details=Txt("",14,Muted,false,true);
            var row=Columns(43,-1,0);
            Glyphs.Icon("bluetooth",22,Orange).Align(HorizontalAlignment.Left).AddTo(row);
            V(Txt("Управление по Bluetooth LE",16,Text,true),details.M(0,6)).M(0,0,18).AddTo(row,1);
            pause.Align(HorizontalAlignment.Right).AddTo(row,2);

            paintPage=()=>{
                version.Text="Версия прошивки   "+(ready&&buds.Id!=null?buds.Id.Firmware:"—");
                serial.Text=ready&&serialShown&&buds.Serial!=null?"Серийный номер   "+buds.Serial:"Серийный номер";
                show.Content=Txt(serialShown?"Скрыть":"Показать",13,Text,true);
                show.IsEnabled=CanChange;
                PaintToggle(voice,ready?buds.Prompts:null);
                PaintToggle(limiter,ready?buds.Limit:null);
                int? value=buds.AutoOff.HasValue?(buds.AutoOff==true?Array.IndexOf(timeOptions,buds.Minutes??-1):0):(int?)null;
                timer.Paint(value,ready&&buds.AutoOff.HasValue);
                details.Text=paused?"Соединение для настроек приостановлено. Чтобы снова управлять наушниками, нажмите «Подключить».":
                  "Освободите канал для JBL Headphones на телефоне. Звук в Windows продолжит работать.";
                pause.Content=Txt(paused?"Подключить":"Отключить",14,Text,true);
                AutomationProperties.SetName(pause,paused?"Подключить управление":"Отключить управление");
                pause.IsEnabled=!busy&&!ringPending&&!needStop;
            };
            return V(deviceBox,Plate(prefs,24).M(0,17),Plate(row,24).M(0,17),
                Txt("Обновление прошивки доступно через JBL Headphones на телефоне.",13.5,Dim,false,true).M(3,16,3));
        }

        const string ManualPage="https://support.jbl.com/on/demandware.static/-/Sites-masterCatalog_Harman/default/dw8b4df1dd/pdfs/JBL_Wave_BUDS_Quick_Start_Guide.pdf";
        const string JblPage="https://www.jbl.com.ph/in-ear-headphones/WAVE-BUDS.html";
        const string ProtocolPage="https://github.com/3xa228148/wavebuds/blob/main/docs/PROTOCOL.md";

        FrameworkElement BuildHelp()
        {
            var status=Txt("",14,Muted,false,true);
            var openBluetooth=ActionButton("Bluetooth",()=>Launch("ms-settings:bluetooth"),"bluetooth");
            var openAudio=ActionButton("Звук Windows",()=>Launch("ms-settings:sound"),"volume").M(10,0);
            var manual=ActionButton("Руководство JBL",()=>Launch(ManualPage),"book").M(10,0);
            var tools=V(Heading("bluetooth","Подключение",18),status.M(0,13),H(openBluetooth,openAudio,manual).M(0,18));
            var howto=V();
            Action<string,string,string> item=(symbol,heading,details)=>{
                var row=Columns(36,-1);
                Glyphs.Icon(symbol,21,Orange).Align(HorizontalAlignment.Left,VerticalAlignment.Top).M(0,2).AddTo(row);
                V(Txt(heading,16,Text,true),Txt(details,14,Muted,false,true).M(0,6)).AddTo(row,1);
                if(howto.Children.Count>0)Rule().M(0,18,0,18).AddTo(howto);
                row.AddTo(howto);
            };
            item("refresh","Если приложение не видит наушники",
                "Достаньте оба наушника из кейса. В Windows выберите JBL WAVE BUDS без суффикса -LE. Закройте JBL Headphones на телефоне, подождите 15 секунд и нажмите F5.");
            item("volume","Если звук стал хуже во время звонка",
                "Для музыки в Windows 10 выбирайте JBL WAVE BUDS Stereo. Если приложение использует микрофон наушников, Windows может перейти в режим гарнитуры. Для стереозвука выберите другой микрофон.");
            item("info","Возможности этой модели",
                "Wave Buds первого поколения поддерживают Ambient Aware и TalkThru. Активного шумоподавления нет. Прочерк вместо заряда означает, что наушник не сообщил процент. Кейс свой заряд не передаёт.");
            item("window","Клавиши управления",
                "Ctrl + 1…6 открывают разделы. В эквалайзере стрелки ← и → выбирают полосу, ↑ и ↓ меняют уровень на 0,5 дБ. Esc закрывает диалог или останавливает поиск.");
            item("ambient","Быстрый доступ в Windows",
                "Наведите указатель на значок Wave Studio на панели задач. Кнопки под миниатюрой окна выключают окружающий звук, включают Ambient Aware или TalkThru.");
            var about=V(H(Photo("Wave.ico",31).M(0,0,10),Txt("Wave Studio",17,Text,true),Txt("1.0",14,Dim).M(9,2)),
                Txt("Независимое приложение для Windows. Профили хранятся локально. Изображения продукта и товарные знаки принадлежат JBL / Harman.",13.5,Muted,false,true).M(0,11));
            var links=H(ActionButton("О наушниках",()=>Launch(JblPage),"arrow",false,36),
                ActionButton("Описание протокола",()=>Launch(ProtocolPage),"arrow",false,36).M(10,0));
            links.M(0,16).AddTo(about);
            paintPage=()=>{
                status.Text=ready?"Управление наушниками доступно. Обновить показания можно клавишей F5.":
                    paused?"Управление отключено. Чтобы вернуться к настройкам наушников, нажмите F5.":
                    failure??"Подключите JBL WAVE BUDS к Windows. Wave Studio найдёт канал для настроек автоматически.";
            };
            return V(Plate(tools),Plate(howto).M(0,17),Plate(about).M(0,17));
        }
    }
}

