using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;
using static WaveStudio.UI;
using static WaveStudio.Glyphs;

namespace WaveStudio
{
    internal sealed partial class Studio : Window
    {
        internal readonly Grid Root = new Grid();
        readonly Grid frame = new Grid();
        readonly Border overlay = new Border {Background=B("#AD090A0D"),Visibility=Visibility.Collapsed};
        readonly Border toast = Box(null,"#292B31",12,"#43444A");
        readonly TextBlock pageTitle = Txt("",26,Text,true);
        readonly TextBlock statusLabel = Txt("",13.5,Muted,true);
        readonly System.Windows.Shapes.Ellipse statusDot = Dot(Dim,7);
        readonly Button[] nav = new Button[Pages.Length];
        static readonly string[] Pages = {"Обзор","Эквалайзер","Жесты","Найти наушники","Настройки","Справка"};
        static readonly string[] Symbols = {"overview","eq","touch","pin","gear","help"};
        readonly ScrollViewer viewport = new ScrollViewer {VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled, Focusable=false, CanContentScroll=false };
        readonly Border pageSlot = new Border();
        readonly StackPanel offline = V();
        readonly System.Windows.Threading.DispatcherTimer pulse = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        readonly DispatcherTimer messageTimer = new DispatcherTimer { Interval=TimeSpan.FromSeconds(4) };
        Button syncButton, powerButton, maxButton;
        int page = -1;
        Action paintPage, fitPage;
        Action closeDialog;
        IInputElement lastFocus;
        bool inTest=false, slimNavigation;
        TextBlock brandCaption, bluetoothCaption;
        FrameworkElement bluetoothArrow;
        StackPanel brand;
        internal Studio(bool preview=false)
        {
#if TEST
            inTest=preview;
#endif
            Title = Program.Title;
            Icon = Picture("Wave.ico");
            Background = B(Back);
            Foreground = B(Text);
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 14;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var work = SystemParameters.WorkArea;
            MinWidth = Math.Min(work.Width, 795);
            MinHeight = Math.Min(work.Height, 602);
            Width = Math.Max(MinWidth, Math.Min(work.Width-36,1150));
            Height = Math.Max(MinHeight, Math.Min(work.Height-32,746));
            ResizeMode = ResizeMode.CanResize;
            WindowStyle = WindowStyle.None;
            WindowChrome.SetWindowChrome(this,new WindowChrome {
                CaptionHeight=0, CornerRadius=new CornerRadius(0), GlassFrameThickness=new Thickness(0),
                ResizeBorderThickness=new Thickness(6), UseAeroCaptionButtons=false
            });
            Content = Root;
            Root.Background = B(Back);
            frame.AddTo(Root);
            var layout = Columns(220,-1).AddTo(frame);
            Sidebar().AddTo(layout);
            SetupTaskbar();
            var main=Rows(86,-1).AddTo(layout,1);
            TopBar().AddTo(main);
            viewport.AddTo(main,0,1);
            var body=V(offline,pageSlot).M(30,0,30,26);
            body.MaxWidth=1160;
            viewport.Content=body;
            var edge=Box(null,Clear,0,"#33343A");
            edge.IsHitTestVisible=false;
            edge.AddTo(Root);
            toast.Align(HorizontalAlignment.Center, VerticalAlignment.Bottom).M(0,0,0,23).AddTo(Root);
            toast.Padding=new Thickness(16,12,16,12);
            toast.MaxWidth=620; toast.Visibility=Visibility.Collapsed;
            toast.Cursor=Cursors.Hand;
            toast.MouseLeftButtonUp+=(s,e)=>toast.Show(false);
            messageTimer.Tick+=(s,e)=>{messageTimer.Stop();toast.Show(false);};
            overlay.AddTo(Root);
            overlay.MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==overlay) closeDialog?.Invoke();};
            KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);
            PreviewKeyDown+=OnShortcut;
            StateChanged+=(s,e)=>{
                Root.Margin=WindowState==WindowState.Maximized ? new Thickness(7) : new Thickness(0);
                maxButton.Content=Glyphs.Icon(WindowState==WindowState.Maximized?"restore":"max",16,Muted,1.65);
                maxButton.ToolTip=WindowState==WindowState.Maximized?"Восстановить":"Развернуть";
            };
            Root.SizeChanged+=(s,e)=>{
                bool compact = Root.ActualWidth<1030;
                bool slim=Root.ActualWidth<930;
                layout.ColumnDefinitions[0].Width=new GridLength(slim?75:compact?205:220);
                if(slim!=slimNavigation)
                {
                    slimNavigation=slim;
                    brandCaption.Show(!slim); bluetoothCaption.Show(!slim); bluetoothArrow.Show(!slim);
                    brand.M(slim?20:23,0);
                    HighlightNav();
                }
                body.Margin=new Thickness(compact?19:30,0,compact?19:30,24);
                main.RowDefinitions[0].Height=new GridLength(Root.ActualHeight<710?72:86);
                if(graph!=null) graph.Height=GraphHeight;
                fitPage?.Invoke();
            };
            Closing += ShutdownRequested;
            Closed += (s,e)=> { pulse.Stop(); messageTimer.Stop(); stereo.Dispose(); };
            pulse.Tick += (s,e)=>Tick();
            LoadProfiles();
            Navigate(0);
            Loaded+=(s,e)=>{
                if (inTest) return;
                Tick();
                pulse.Start();
                BeginConnection();
            };
        }

        void DragRegion(FrameworkElement element)
        {
            element.MouseLeftButtonDown += (s,e)=>{
                if(e.Handled || e.ButtonState!=MouseButtonState.Pressed) return;
                if(e.ClickCount==2) SwitchSize();
                else try { DragMove(); } catch(InvalidOperationException) { }
            };
        }
        void SwitchSize(){ WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized; }

        Border Sidebar()
        {
            var side=Rows(86,0,-1,0);
            var logoText=brandCaption=Txt("Wave Studio",20,Text,true);
            logoText.FontWeight=FontWeights.Bold;
            var logo=brand=H(Photo("Wave.ico",35).M(0,0,11),logoText).M(23,0,0,0).AddTo(side);
            logo.Background=B(Clear);
            DragRegion(logo);
            var buttons = V().M(14,20,14).AddTo(side,0,1);
            for (int i=0;i<5;i++)
            {
                int index=i;
                nav[i]=ButtonOf(null,()=>Navigate(index),Clear,11,Clear,48).M(0,0,0,7).AddTo(buttons);
                nav[i].HorizontalContentAlignment=HorizontalAlignment.Stretch;
                AutomationProperties.SetName(nav[i],Pages[i]);
            }
            var spacer=new Border{ Background=B(Clear) }.AddTo(side,0,2);
            DragRegion(spacer);
            var bottom=V().M(14,0,14,19).AddTo(side,0,3);
            Rule().M(8,0,8,13).AddTo(bottom);
            var link=Columns(30,-1,17).M(13,0,12);
            Glyphs.Icon("bluetooth",20,Muted).AddTo(link);
            bluetoothCaption=Txt("Bluetooth",14.5,Muted).AddTo(link,1);
            bluetoothArrow=Glyphs.Icon("arrow",15,Dim).AddTo(link,2);
            var system = ButtonOf(link,()=>Launch("ms-settings:bluetooth"),Clear,10,Clear,44).AddTo(bottom);
            system.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            system.ToolTip="Параметры Bluetooth в Windows";
            AutomationProperties.SetName(system,"Открыть Bluetooth в параметрах Windows");
            nav[5] = ButtonOf(null,()=>Navigate(5),Clear,10,Clear,44).M(0,3).AddTo(bottom);
            nav[5].HorizontalContentAlignment=HorizontalAlignment.Stretch;
            AutomationProperties.SetName(nav[5],Pages[5]);
            var result=Box(side,Rail,0,"#26272E");
            result.BorderThickness=new Thickness(0,0,1,0);
            return result;
        }
        Grid TopBar()
        {
            var row=Columns(-1,0,0,0,0,0).M(30,0,13,0);
            var titleRegion=Box(pageTitle,Clear,0,Clear);
            titleRegion.AddTo(row);
            DragRegion(titleRegion);
            var live=H(statusDot.M(0,1,8),statusLabel);
            live.M(10,0,17).AddTo(row,1);
            syncButton=IconButton("refresh","Обновить данные  (F5)",()=>{if(connecting)CancelSearch();else ManualSync();},36,Muted,Clear,18).AddTo(row,2);
            powerButton=IconButton("power","Выключить наушники",AskPower,36,Muted,Clear,18).M(1,0).AddTo(row,3);
            new Border{Width=1,Height=20,Background=B(Line)}.M(13,0,13).AddTo(row,4);
            var controls=H().AddTo(row,5);
            var min=IconButton("min","Свернуть",()=>WindowState=WindowState.Minimized,34,Muted,Clear,17).AddTo(controls);
            maxButton=IconButton("max","Развернуть",SwitchSize,34,Muted,Clear,16).AddTo(controls);
            var close=IconButton("close","Закрыть",Close,34,Muted,Clear,17).AddTo(controls);
            close.MouseEnter+=(s,e)=>close.Background=B("#9C302E");
            close.MouseLeave+=(s,e)=>close.Background=B(Clear);
            foreach(var button in new[]{min,maxButton,close}) {button.Focusable=false;button.Width=37;}
            return row;
        }
        void HighlightNav()
        {
            for(int i=0;i<Pages.Length;i++)
            {
                var button=nav[i];
                bool selected=i==page;
                var c=selected?Orange:Muted;
                button.Background=B(selected?"#36251F":Clear);
                button.BorderBrush=B(selected?"#563323":Clear);
                button.BorderThickness=new Thickness(1);
                button.ToolTip=slimNavigation?Pages[i]:null;
                AutomationProperties.SetHelpText(button,selected?"Открыто":"");
                if(slimNavigation)
                {
                    button.Content=Glyphs.Icon(Symbols[i],21,c,selected?2:1.75).Align(HorizontalAlignment.Center);
                    continue;
                }
                var panel=Columns(31,-1).M(12,0,6);
                Glyphs.Icon(Symbols[i],20,c,selected?2:1.75).Align(HorizontalAlignment.Left).AddTo(panel);
                Txt(Pages[i],i==5?14.5:15,c,selected).AddTo(panel,1);
                button.Content=panel;
            }
        }
        internal void Navigate(int destination)
        {
            if (destination==page || destination<0 || destination>=Pages.Length) return;
            if (ringPending && page==3) { _=StopRing(); }
            page=destination;
            HighlightNav();
            pageTitle.Text=Pages[page];
            paintPage=null;fitPage=null;
            FrameworkElement view;
            switch(page)
            {
                case 1: view=BuildEq(); break;
                case 2: view=BuildGestures(); break;
                case 3: view=BuildFinder(); break;
                case 4: view=BuildSettings(); break;
                case 5: view=BuildHelp(); break;
                default: view=BuildOverview(); break;
            }
            pageSlot.Child=view;
            viewport.ScrollToTop();
            RenderState();
            if(IsLoaded && !inTest && SystemParameters.ClientAreaAnimation)
                view.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.68,1,TimeSpan.FromMilliseconds(150)));
        }

        void OnShortcut(object sender, KeyEventArgs e)
        {
            if (e.Key==Key.Escape)
            {
                if(closeDialog!=null) closeDialog();
                else if(ringPending||buds.FindLeft==true||buds.FindRight==true) _=StopRing();
                else toast.Show(false);
                e.Handled=true; return;
            }
            if(closeDialog!=null) return;
            if (e.Key==Key.F5) { ManualSync(); e.Handled=true; }
            if(Keyboard.Modifiers==ModifierKeys.Control && e.Key>=Key.D1 && e.Key<=Key.D6)
            { Navigate((int)e.Key-(int)Key.D1); e.Handled=true; }
        }
        void Launch(string address)
        {
            try { Process.Start(new ProcessStartInfo(address){UseShellExecute=true}); }
            catch { Notice("Windows не удалось открыть ссылку.",true); }
        }
        void Notice(string message,bool error=false)
        {
            messageTimer.Stop();
            var row=Columns(29,-1);
            Glyphs.Icon(error?"warning":"check",19,error?Danger:Mint).Align(HorizontalAlignment.Left).AddTo(row);
            Txt(message,14,Text,false,true).AddTo(row,1);
            toast.Child=row; toast.Show(true); messageTimer.Start();
        }
        void Dismiss()
        {
            closeDialog=null;
            overlay.Child=null;
            overlay.Show(false);
            frame.IsEnabled=true;
            PaintTaskbar();
            if(lastFocus!=null) Keyboard.Focus(lastFocus);
        }
        void Dialog(FrameworkElement contents, UIElement focus, Action cancel=null, double width=446)
        {
            if(closeDialog!=null) closeDialog();
            lastFocus = Keyboard.FocusedElement;
            frame.IsEnabled=false;
            var panel=Box(contents,"#1C1D22",20,"#393A40",25);
            panel.Width=width;
            panel.Align(HorizontalAlignment.Center);
            overlay.Child=panel; overlay.Show(true);
            closeDialog=()=>{Dismiss();cancel?.Invoke();};
            PaintTaskbar();
            focus?.Focus();
        }
        void Confirm(string title, string message, string yes, Action ok, string symbol="info")
        {
            var cancel=ActionButton("Отмена",()=>closeDialog?.Invoke());
            var accept=ActionButton(yes,()=>{Dismiss();ok();},null,true).M(10,0);
            var head=H(Glyphs.Icon(symbol,23,Orange).M(0,0,10),Txt(title,19,Text,true));
            var content=V(head,Txt(message,14.5,Muted,false,true).M(0,15),
                H(cancel,accept).Align(HorizontalAlignment.Right).M(0,24));
            Dialog(content,cancel);
        }

        void Pick(string title, string[] items, int active, Action<int> pick)
        {
            var head=Columns(-1,0);
            Txt(title,19,Text,true).AddTo(head);
            var cross=IconButton("close","Закрыть",()=>closeDialog?.Invoke(),32).AddTo(head,1);
            var list=V();
            Button focus=null;
            for(int i=0;i<items.Length;i++)
            {
                int k=i;
                var option=Columns(-1,22);
                Txt(items[i],15,k==active?Orange:Text,k==active).AddTo(option);
                if(k==active) Checkmark().AddTo(option,1);
                var choice=ButtonOf(option,()=>{Dismiss();pick(k);},k==active?Soft:Clear,9,Clear,41).M(0,2).AddTo(list);
                choice.Padding=new Thickness(12,0,12,0);
                choice.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                AutomationProperties.SetName(choice,items[k]);
                if(k==active || focus==null) focus=choice;
            }
            var scroll=new ScrollViewer{MaxHeight=Math.Max(165,Math.Min(425,Root.ActualHeight-190)),
                Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
            Dialog(V(head,scroll.M(0,14)),focus,null,410);
        }
    }
}

