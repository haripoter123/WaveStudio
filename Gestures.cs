using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static WaveStudio.UI;

namespace WaveStudio
{
    internal sealed partial class Studio
    {
        static readonly string[] GestureTitles={"Воспроизведение","Окружающий звук","Громкость","Без действий"};
        static readonly string[] GestureEvents={"Одно касание","Два касания","Три касания","Удержание"};
        static readonly string[] ActionTitles={"Пуск / пауза","Следующий трек","Предыдущий трек","Громче","Тише",
            "Ambient Aware","TalkThru","Голосовой помощник","Без действия"};
        readonly byte[][] mappingDraft=new byte[2][];

        internal static string ActionName(byte id)
        {
            int i=Array.IndexOf(Protocol.Actions,id);
            return i<0?"Действие JBL":ActionTitles[i];
        }
        internal static int GestureIndex(byte[] mapping)
        {
            if(mapping==null) return -1;
            return Array.FindIndex(Protocol.GesturePresets,p=>p.SequenceEqual(mapping));
        }
        byte[] DisplayMapping(int side)=>mappingDraft[side]??buds.Gestures[side];

        void PickGesture(int side)
        {
            if(!CanChange||buds.Gestures[side]==null)return;
            Pick(side==0?"Левый наушник":"Правый наушник",GestureTitles,GestureIndex(DisplayMapping(side)),index=>{
                mappingDraft[side]=(byte[])Protocol.GesturePresets[index].Clone();
                paintPage?.Invoke();
            });
        }
        void PickAction(int side,int action)
        {
            var before=DisplayMapping(side);
            if(!CanChange||before==null)return;
            Pick(GestureEvents[action]+(side==0?" слева":" справа"),ActionTitles,Array.IndexOf(Protocol.Actions,before[action]),index=>{
                var values=(byte[])before.Clone();
                values[action]=Protocol.Actions[index];
                mappingDraft[side]=values;
                paintPage?.Invoke();
            });
        }
        async void SetMapping(int side)
        {
            byte[] edits=mappingDraft[side];
            if(edits==null||!CanChange||buds.Gestures[side]==null)return;
            if(edits.Any(a=>!Protocol.Actions.Contains(a))) {Notice("Выберите действие для каждого жеста.",true);return;}
            bool ok=await Change(Feature.Gestures,Protocol.Gesture(side,edits),
                b=>b.Gestures[side]!=null && b.Gestures[side].SequenceEqual(edits),
                side==0?"Жесты левого наушника обновлены.":"Жесты правого наушника обновлены.");
            if(ok && mappingDraft[side]==edits)
            {mappingDraft[side]=null; paintPage?.Invoke();}
        }

        FrameworkElement BuildGestures()
        {
            var cards=Columns(-1,16,-1);
            var render=new Action[2];
            for(int pos=0;pos<2;pos++)
            {
                int side=pos;
                var group=V();
                var intro=Columns(91,-1,0).AddTo(group);
                var photo=Photo("buds.png",81,side).Align(HorizontalAlignment.Left).AddTo(intro);
                var title=Txt(side==0?"Левый":"Правый",22,Text,true);
                var status=Txt("—",13.5,Muted);
                V(title,status.M(0,3)).Align(HorizontalAlignment.Stretch).AddTo(intro,1);
                SmallPill(side==0?"L":"R",Orange,Soft).Align(HorizontalAlignment.Right).AddTo(intro,2);
                var pick=ButtonOf(null,()=>PickGesture(side),Hi,11,Line,47).M(0,14).AddTo(group);
                pick.Padding=new Thickness(14,0,14,0);
                pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                var assignments=V().M(0,13).AddTo(group);
                var rows=new Button[4];
                for(int n=0;n<4;n++)
                {
                    int item=n;
                    var row=ButtonOf(null,()=>PickAction(side,item),Clear,8,Clear,50);
                    row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    row.Padding=new Thickness(4,0,4,0);
                    rows[n]=row.AddTo(assignments);
                    if(n<3)Rule().AddTo(assignments);
                }
                var actions=Columns(-1,10,-1).M(0,18).AddTo(group);
                var reset=ActionButton("Отменить",()=>{mappingDraft[side]=null;paintPage?.Invoke();}).AddTo(actions);
                var apply=ActionButton("Применить",()=>SetMapping(side),null,true).AddTo(actions,2);
                Plate(group,21).AddTo(cards,side*2);
                render[side]=()=>{
                    var mapping=DisplayMapping(side);
                    var index=GestureIndex(mapping);
                    string caption=mapping==null?"Нет данных":index>=0?GestureTitles[index]:"Свои жесты";
                    var choice=Columns(29,-1,20);
                    Glyphs.Icon("touch",19,Orange).Align(HorizontalAlignment.Left).AddTo(choice);
                    Txt(caption,15,Text,true).AddTo(choice,1);
                    Glyphs.Icon("down",18,Muted).AddTo(choice,2);
                    pick.Content=choice;
                    pick.IsEnabled=ready && buds.Gestures[side]!=null;
                    AutomationProperties.SetName(pick,caption);
                    var charge=side==0?buds.Left:buds.Right;
                    bool pending=mappingDraft[side]!=null&&(buds.Gestures[side]==null||!mappingDraft[side].SequenceEqual(buds.Gestures[side]));
                    status.Text=pending?"Есть изменения":charge.HasValue?"Заряд "+charge+"%":ready?"Нет данных о заряде":"Нет связи";
                    status.Foreground=B(pending?Orange:Muted);
                    reset.IsEnabled=mappingDraft[side]!=null&&!busy;
                    apply.IsEnabled=pending&&CanChange&&buds.Gestures[side]!=null;
                    for(int j=0;j<4;j++)
                    {
                        string action=mapping!=null?ActionName(mapping[j]):"—";
                        var details=Columns(0,-1,17);
                        Txt(GestureEvents[j],14,Muted).M(0,0,9).AddTo(details);
                        var selected=Txt(action,14,Text,true);
                        selected.TextAlignment=TextAlignment.Right;
                        selected.M(0,0,6).AddTo(details,1);
                        Glyphs.Icon("down",15,Dim).AddTo(details,2);
                        rows[j].Content=details;
                        rows[j].IsEnabled=pick.IsEnabled;
                        rows[j].ToolTip=action;
                        AutomationProperties.SetName(rows[j],GestureEvents[j]+". "+action);
                    }
                };
            }
            var calls=V(Heading("phone","Во время звонка",17),
                Txt("Дважды коснитесь наушника, чтобы ответить или завершить разговор. Удерживайте сенсор, чтобы отклонить входящий вызов или отключить микрофон во время разговора.",14,Muted,false,true).M(0,11));
            paintPage=()=>{foreach(var draw in render) draw();};
            return V(cards,Plate(calls,20).M(0,17));
        }
    }
}

