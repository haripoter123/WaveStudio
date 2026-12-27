using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using static WaveStudio.UI;

namespace WaveStudio
{
    internal sealed partial class Studio
    {
        Profiles saved;
        EqCurve draft;
        EqCurve manual;
        CurveEditor graph;
        void LoadProfiles()
        {
            saved=new Profiles(Profiles.DefaultPath);
            if(inTest)return;
            try { saved.Load(); } catch { Notice("Не удалось прочитать профили эквалайзера на этом компьютере.",true); }
        }
        double EditorSpace=>(Root.ActualHeight>0?Root.ActualHeight:Height)-(offline.Visibility==Visibility.Visible?82:0);
        double GraphHeight=>Math.Max(186,Math.Min(344,EditorSpace-487));
        EqCurve VisibleCurve => draft ?? buds.Eq ?? EqCurve.Presets[0];
        void Edit(EqCurve next)
        {
            draft=next;
            if(next!=null && next.Category==EqCurve.User) manual=next;
            if(page==1) paintPage?.Invoke();
        }

        FrameworkElement BuildEq()
        {
            var profiles=V();
            var header=Columns(-1,0).AddTo(profiles);
            Heading("music","Профиль звука",18).AddTo(header);
            var current=Txt("",13.5,Muted).AddTo(header,1);
            var strip=new UniformGrid{Rows=1,Columns=6}.M(-5,18,-5).AddTo(profiles);
            var selectors=new Button[6];
            for(int i=0;i<selectors.Length;i++)
            {
                int index=i;
                var b=ButtonOf(null,()=>Edit(index<5?EqCurve.Presets[index]:manual??EqCurve.Custom(VisibleCurve.Gains)),Hi,12,Line,83);
                b.M(5,0,5).AddTo(strip);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                selectors[i]=b;
                AutomationProperties.SetName(b,index<5?EqCurve.Presets[index].Title:"Своя кривая");
            }
            var form=V();
            var control=Columns(-1,0).AddTo(form);
            var title=Txt("10 полос",18,Text,true).AddTo(control);
            ActionButton("Выровнять",()=>Edit(EqCurve.Custom(new float[10])),null,false,35).AddTo(control,1);
            graph=new CurveEditor(VisibleCurve.Gains) { Height=GraphHeight };
            graph.Edited+=values=>Edit(EqCurve.Custom(values));
            graph.M(0,12).AddTo(form);
            Txt("Перетаскивайте точки по вертикали. Двойной щелчок сбрасывает полосу до 0 дБ.",13,Dim,false,true).M(0,9).AddTo(form);
            var footer=Columns(0,0,-1,0,0);
            var library=ActionButton("Мои профили",ShowProfiles,"book").AddTo(footer);
            var add=ActionButton("Сохранить",SaveProfile,"save").M(10,0).AddTo(footer,1);
            var clear=ActionButton("Отменить",()=>Edit(null)).AddTo(footer,3);
            var send=ActionButton("Применить",ApplyEq,"check",true).M(10,0).AddTo(footer,4);
            var presetPanel=Plate(profiles);
            var graphPanel=Plate(form);
            var panel=V(presetPanel,graphPanel.M(0,16),footer.M(0,17));
            fitPage=()=>{
                bool small=EditorSpace<679;
                graph.Height=GraphHeight;
                presetPanel.Padding=graphPanel.Padding=new Thickness(small?14:22);
                strip.M(-5,small?10:18,-5);
                foreach(var button in selectors)button.Height=small?72:83;
                graphPanel.M(0,small?12:16);
                footer.M(0,small?12:17);
            };

            paintPage=()=>{
                fitPage();
                var selected=VisibleCurve;
                current.Text=ready&&buds.Eq!=null ? "На наушниках  ·  "+(buds.Eq.Category==0?"Без эквалайзера":buds.Eq.Title)
                    : "Редактор на компьютере";
                graph.Set(selected.Gains);
                for(int i=0;i<6;i++)
                {
                    var b=selectors[i];
                    var curve=i<5?EqCurve.Presets[i]:manual??(selected.Category==EqCurve.User?selected:EqCurve.Custom(new float[10]));
                    bool chosen=selected.Category==curve.Category&&(ready&&buds.Eq!=null||draft!=null);
                    b.Background=B(chosen?Soft:"#222329");
                    b.BorderBrush=B(chosen?Bright:"#32343B");
                    var line=new CurveEditor(curve.Gains,true,chosen?Orange:"#ACADB7");
                    var name=Txt(i==5?"Свой":curve.Title,14,chosen?Orange:Text,true);
                    name.TextAlignment=TextAlignment.Center;
                    b.Content=V(line.M(15,0,15,6),name.M(2,0,2));
                    AutomationProperties.SetHelpText(b,chosen?"Выбрано":"");
                }
                title.Text=selected.Category==EqCurve.User && selected.Title!="Свой профиль"?selected.Title+"  ·  10 полос":"10 полос";
                clear.IsEnabled=draft!=null && !busy;
                send.IsEnabled=CanChange&&buds.Eq!=null&&draft!=null&&!draft.SameAs(buds.Eq)
                    && (draft.Category!=EqCurve.User||buds.Factory!=null||draft.Gains.All(x=>x==0));
                send.ToolTip=!ready?"Подключите наушники":selected.Category==EqCurve.User&&buds.Factory==null
                    ?"Обновите данные, чтобы получить заводскую кривую":"Записать выбранную кривую в наушники";
                ToolTipService.SetShowOnDisabled(send,true);
                library.ToolTip=saved.Items.Count+" сохранено на этом компьютере";
            };
            return panel;
        }
        async void ApplyEq()
        {
            var chosen=draft;
            if(chosen==null||!CanChange||buds.Eq==null)return;
            byte[] frame;
            try {frame=chosen.Command(buds.Factory);}
            catch(Exception ex){Notice(Explain(ex),true);return;}
            if(await Change(Feature.Eq,frame,h=>chosen.SameAs(h.Eq),"Эквалайзер обновлён в наушниках.") && draft==chosen)
                Edit(null);
        }

        void SaveProfile()
        {
            var curve=VisibleCurve;
            var name=new TextBox { MaxLength=28,Height=44, Text=curve.Category==EqCurve.User && curve.Title!="Свой профиль"?
                curve.Title:"Мой звук "+(saved.Items.Count+1) };
            AutomationProperties.SetName(name,"Название профиля");
            var hint=Txt("Профиль сохранится на этом компьютере.",13.5,Muted,false,true);
            var back=ActionButton("Отмена",()=>closeDialog?.Invoke());
            var apply=ActionButton("Сохранить",()=>{
                if(!Profiles.ValidName(name.Text))return;
                string title=name.Text.Trim();
                Dismiss();
                Action write=()=>{
                    try {
                        if(inTest) return;
                        saved.Save(title,curve.Gains);
                        manual=EqCurve.Custom(curve.Gains,title);
                        if(page==1)paintPage();
                        Notice("Профиль «"+title+"» сохранён.");
                    }
                    catch(InvalidOperationException e){Notice(e.Message,true);}
                    catch(Exception){Notice("Не удалось сохранить профиль. Проверьте доступ к папке приложения.",true);}
                };
                if(saved.Items.Any(p=>String.Equals(p.Title,title,StringComparison.OrdinalIgnoreCase)))
                    Confirm("Заменить профиль?","На этом компьютере уже есть профиль «"+title+"». Новые значения заменят прежние.","Заменить",write,"save");
                else write();
            },"save",true).M(10,0);
            name.TextChanged+=(s,e)=>apply.IsEnabled=Profiles.ValidName(name.Text);
            name.KeyDown+=(s,e)=>{if(e.Key==Key.Enter&&apply.IsEnabled){e.Handled=true;apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
            var actions=H(back,apply).Align(HorizontalAlignment.Right);
            Dialog(V(Txt("Сохранить профиль",20,Text,true),hint.M(0,9),name.M(0,18),actions.M(0,22)),name);
            name.SelectAll();
        }
        void ShowProfiles()
        {
            var heading=Columns(-1,0);
            Txt("Мои профили",20,Text,true).AddTo(heading);
            var close=IconButton("close","Закрыть",()=>closeDialog?.Invoke(),32).AddTo(heading,1);
            var list=V();
            foreach(var item in saved.Items)
            {
                var row=Columns(-1,46).M(0,5).AddTo(list);
                var info=Columns(75,-1);
                new CurveEditor(item.Gains,true).M(0,0,14).AddTo(info);
                Txt(item.Title,14,Text,true).AddTo(info,1);
                var profile=ButtonOf(info,()=>{Dismiss();Edit(item);},Hi,10,Line,50);
                profile.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                profile.Padding=new Thickness(13,0,12,0);
                profile.AddTo(row);
                AutomationProperties.SetName(profile,item.Title);
                IconButton("trash","Удалить «"+item.Title+"»",()=>{
                    Dismiss();
                    Confirm("Удалить профиль?","«"+item.Title+"» будет удалён с компьютера. Звук наушников не изменится.","Удалить",()=>{
                        try{if(!inTest)saved.Remove(item);ShowProfiles();}
                        catch{Notice("Не удалось удалить профиль.",true);}
                    },"trash");
                },36,Muted).M(7,0).AddTo(row,1);
            }
            var scroll=new ScrollViewer{Content=list,MaxHeight=Math.Max(130,Math.Min(330,ActualHeight-230)),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            var text=saved.Items.Count==0?"Сохраните первую кривую, чтобы быстро вернуться к ней.":"Выберите кривую и нажмите «Применить» в редакторе.";
            var add=ActionButton("Сохранить текущий профиль",()=>{Dismiss();SaveProfile();},"save",true);
            Dialog(V(heading,Txt(text,14,Muted,false,true).M(0,8),scroll.M(0,15),add.M(0,16)),close,null,466);
        }
    }
}

