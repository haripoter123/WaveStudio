using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shell;
using static WaveStudio.UI;

namespace WaveStudio
{
    internal sealed partial class Studio
    {
        readonly ThumbButtonInfo[] shortcuts = new ThumbButtonInfo[3];
        void SetupTaskbar()
        {
            TaskbarItemInfo=new TaskbarItemInfo{Description="JBL Wave Buds"};
            var symbols=new[]{"off","ambient","talk"};
            var tips=new[]{"Отключить окружающий звук","Включить Ambient Aware","Включить TalkThru"};
            for(int i=0;i<3;i++)
            {
                int k=i;
                var btn=new ThumbButtonInfo{
                    Description=tips[i],
                    ImageSource=Glyphs.TaskbarGlyph(symbols[i]),
                    IsEnabled=false,
                    DismissWhenClicked=true
                };
                btn.Click+=(s,e)=>SetAmbient(k);
                shortcuts[i]=btn;
                TaskbarItemInfo.ThumbButtonInfos.Add(btn);
            }
        }

        void PaintTaskbar()
        {
            if(TaskbarItemInfo==null)return;
            string title="JBL Wave Buds";
            if(ready && buds.HasBattery)
                title+="   L "+(buds.Left.HasValue?buds.Left+"%":"—")+"    R "+(buds.Right.HasValue?buds.Right+"%":"—");
            TaskbarItemInfo.Description=title;
            for(int i=0;i<3;i++) shortcuts[i].IsEnabled=CanChange&&closeDialog==null&&buds.Ambient.HasValue&&buds.Ambient!=i;
        }

        void SetAmbient(int next)
        {
            if(!CanChange||!buds.Ambient.HasValue||buds.Ambient==next||closeDialog!=null)return;
            _=Change(Feature.Ambient,Protocol.Ambient(next),v=>v.Ambient==next);
        }
    }
}

