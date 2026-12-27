using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static WaveStudio.UI;

namespace WaveStudio
{
    internal sealed partial class Studio
    {
        Slider level;
        Button mute;
        TextBlock percent;
        bool readingVolume;

        FrameworkElement BuildOverview()
        {
            var stack=V();
            var hero=new Grid { Height=226 };
            new SoundField().AddTo(hero);
            var left=V().Align(HorizontalAlignment.Left).M(32,0,0,2).AddTo(hero);
            var name=Txt("JBL Wave Buds",36,Text,true).AddTo(left);
            name.FontWeight=FontWeights.Bold;
            var batteryLine=H().M(1,16,0,0).AddTo(left);
            var cells=new Battery[2];
            var values=new TextBlock[2];
            for(int i=0;i<2;i++)
            {
                if(i==1) new Border{Width=1,Height=18,Background=B("#4C4C51")}.M(19,0,19).AddTo(batteryLine);
                var side=Txt(i==0?"L":"R",13,Muted,true);
                var circle=Box(side,"#35353B",8,Clear);
                circle.Width=25;circle.Height=25;
                side.TextAlignment=TextAlignment.Center;
                var cluster=H(circle,(cells[i]=new Battery()).M(9,0,9),(values[i]=Txt("—",16,Text,true)));
                cluster.ToolTip=i==0?"Левый наушник":"Правый наушник";
                cluster.AddTo(batteryLine);
            }
            var vol=H().M(-7,23).AddTo(left);
            mute=IconButton("volume","Выключить звук",()=>{
                if(!stereo.ToggleMute()) Notice("Выход JBL Stereo недоступен.",true);
                PaintVolume();
            },36,Text,Clear,21).AddTo(vol);
            level=new Slider{Minimum=0,Maximum=100,SmallChange=1,LargeChange=5,
                TickFrequency=1,IsSnapToTickEnabled=true,Width=213,Cursor=Cursors.Hand,
                Style=(Style)Application.Current.Resources["SoundSlider"]};
            level.M(6,0,13).AddTo(vol);
            AutomationProperties.SetName(level,"Громкость JBL Wave Buds Stereo в Windows");
            percent=Txt("—",14,Text,true).AddTo(vol);
            percent.MinWidth=43;
            level.ValueChanged+=(s,e)=>{
                if(readingVolume || inTest || !stereo.Available) return;
                if(!stereo.SetLevel((int)Math.Round(level.Value))) Notice("Windows не удалось установить громкость JBL.",true);
                PaintVolume();
            };
            level.PreviewMouseWheel+=(s,e)=>{
                if(!level.IsEnabled) return;
                level.Value=Math.Min(100,Math.Max(0,level.Value+Math.Sign(e.Delta)*2));
                e.Handled=true;
            };
            var outer=Box(hero,Clear,20,"#3B3230");
            outer.AddTo(stack);

            var ambientPane=V();
            Heading("wave","Окружающий звук",19).AddTo(ambientPane);
            var modes=Columns(-1,12,-1,12,-1).M(0,19).AddTo(ambientPane);
            var labels=new[]{"Выкл.","Ambient Aware","TalkThru"};
            var descriptions=new[]{"Только звук наушников","Слышно, что вокруг","Музыка тише для беседы"};
            var symbols=new[]{"off","ambient","talk"};
            var options=new Button[3];
            for(int i=0;i<3;i++)
            {
                int k=i;
                var button=ButtonOf(null,()=>SetAmbient(k),Hi,13,Line,100);
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.VerticalContentAlignment=VerticalAlignment.Stretch;
                AutomationProperties.SetName(button,labels[k]+". "+descriptions[k]);
                options[i]=button.AddTo(modes,i*2);
            }
            var ambientBox=Plate(ambientPane,22).M(0,17).AddTo(stack);

            var pair=Columns(-1,16,-1).M(0,17).AddTo(stack);
            var smart=V();
            var smarter=Columns(-1,0).AddTo(smart);
            Heading("smart","Smart Audio & Video",18).AddTo(smarter);
            var smartToggle=Toggle("Smart Audio & Video",()=>RequestSmart(buds.Smart==0?1:0)).AddTo(smarter,1);
            var smartHint=Txt("",14,Muted,false,true).M(0,11,0,0).AddTo(smart);
            smartHint.MinHeight=39;
            var smartButtons=new Segments(new[]{"Аудио","Видео"},k=>RequestSmart(k+1),new[]{"music","video"},47);
            smartButtons.Root.M(0,11).AddTo(smart);
            var smartBox=Plate(smart).AddTo(pair);

            var voicePane=V();
            var upper=Columns(-1,0).AddTo(voicePane);
            Heading("mic","VoiceAware",18).AddTo(upper);
            var voiceToggle=Toggle("VoiceAware",()=>{
                if(!CanChange || !buds.VoiceOn.HasValue) return;
                bool target=buds.VoiceOn!=true;
                _=Change(Feature.Voice,Protocol.Voice(target,buds.VoiceLevel??2),v=>v.VoiceOn==target);
            }).AddTo(upper,1);
            var desc=Txt("Насколько хорошо вы слышите свой голос во время звонка.",14,Muted,false,true).M(0,11).AddTo(voicePane);
            desc.MinHeight=39;
            var voices=new Segments(new[]{"Низкий","Средний","Высокий"},k=>{
                if(!CanChange||buds.VoiceOn!=true||buds.VoiceLevel==k+1) return;
                _=Change(Feature.Voice,Protocol.Voice(true,k+1),v=>v.VoiceOn==true&&v.VoiceLevel==k+1);
            },null,47);
            voices.Root.M(0,11).AddTo(voicePane);
            var voiceBox=Plate(voicePane).AddTo(pair,2);

            fitPage=()=>{
                var available=Root.ActualHeight>0?Root.ActualHeight:Height;
                double missing=Math.Max(0,Math.Min(136,746-available+(offline.Visibility==Visibility.Visible?83:0)));
                double extra=Math.Max(0,Math.Min(152,available-746));
                hero.Height=226-.46*missing+.43*extra;
                var pad=Math.Max(14,22-Math.Ceiling(missing*.068));
                ambientBox.Padding=smartBox.Padding=voiceBox.Padding=new Thickness(pad);
                var gap=Math.Max(10,17-Math.Ceiling(.066*missing));
                ambientBox.M(0,gap); pair.M(0,gap);
                modes.M(0,Math.Max(10,19-Math.Ceiling(.095*missing)));
                foreach(var button in options)button.Height=Math.Max(76,100-.19*missing+.13*extra);
                vol.M(-7,Math.Max(10,23-.12*missing));
                batteryLine.M(1,Math.Max(9,16-.075*missing));
            };

            paintPage=()=>{
                fitPage();
                int?[] charges={buds.Left,buds.Right};
                for(int i=0;i<2;i++)
                {
                    values[i].Text=ready&&charges[i].HasValue?charges[i]+"%":"—";
                    cells[i].Update(ready?charges[i]:null,i==0?buds.ChargingLeft:buds.ChargingRight);
                }
                for(int i=0;i<3;i++)
                {
                    var button=options[i];
                    bool active=ready&&buds.Ambient==i;
                    button.Background=B(active?"#3A271F":"#222329");
                    button.BorderBrush=B(active?"#ED783D":"#30323A");
                    var contents=Rows(-1,0).M(15,13,15,14);
                    var top=Columns(-1,20).AddTo(contents);
                    H(Glyphs.Icon(symbols[i],22,active?Orange:Muted).M(0,0,10),
                        Txt(labels[i],16,active?Orange:Text,true)).AddTo(top);
                    if(active) Checkmark().AddTo(top,1);
                    else
                    {
                        var circle=Box(null,Clear,10,"#50525C");
                        circle.Width=circle.Height=17;
                        circle.AddTo(top,1);
                    }
                    Txt(descriptions[i],13.5,active?"#E5BDA8":Muted).M(0,1,0,1).AddTo(contents,0,1);
                    button.Content=contents;
                    button.IsEnabled=ready&&buds.Ambient.HasValue&& !ringPending;
                    AutomationProperties.SetHelpText(button,active?"Выбрано":"");
                }
                bool canSmart=ready&&buds.Smart.HasValue;
                bool isSmart=canSmart&&buds.Smart>0;
                PaintToggle(smartToggle,canSmart?(bool?)isSmart:null);
                smartButtons.Paint(isSmart?buds.Smart-1:null,canSmart&&!ringPending);
                smartHint.Text=buds.Smart==2?"Меньше задержка между звуком и изображением в видео и играх." :
                    buds.Smart==1?"Приоритет качества звука при прослушивании музыки.":
                    "Выберите качество звучания или меньшую задержку для видео.";
                PaintToggle(voiceToggle,ready?buds.VoiceOn:null);
                voices.Paint(buds.VoiceOn==true?buds.VoiceLevel-1:null,ready&&buds.VoiceOn==true&&!ringPending);
                PaintVolume();
            };
            if(!inTest) stereo.Poll();
            return stack;
        }

        void RequestSmart(int next)
        {
            if(!CanChange || buds.Smart==next || !buds.Smart.HasValue) return;
            string mode=next==1?"«Аудио»":next==2?"«Видео»":"обычный режим";
            Confirm("Переключить режим звука?",
                "При переходе в "+mode+" наушники могут перезапуститься. Звук прервётся примерно на 10–15 секунд. Wave Studio подключится снова.",
                "Переключить",()=>ChangeSmart(next),"smart");
        }

        void PaintVolume()
        {
            if(level==null||page!=0) return;
            bool present=HaveAudio;
            bool muted=stereo.Muted;
            int value=AudioReading;
            readingVolume=true;
            try
            {
                if(!level.IsMouseCaptureWithin) level.Value=present?value:0;
                percent.Text=present?value+"%":"—";
                mute.IsEnabled=level.IsEnabled=present;
                string symbol=muted||value==0?"mute":"volume";
                if((string)mute.CommandParameter!=symbol)
                {
                    mute.CommandParameter=symbol;
                    mute.Content=Glyphs.Icon(symbol,21,muted?Orange:Text);
                }
                string hint=present?(muted?"Включить звук":"Выключить звук"):"Подключите JBL WAVE BUDS Stereo к Windows";
                mute.ToolTip=hint;
                AutomationProperties.SetName(mute,hint);
                level.ToolTip=present?"Громкость JBL WAVE BUDS Stereo в Windows":hint;
                ToolTipService.SetShowOnDisabled(level,true);
            }
            finally { readingVolume=false; }
        }
    }
}

