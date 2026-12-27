using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using static WaveStudio.UI;

namespace WaveStudio
{
    internal sealed class CurveEditor : FrameworkElement
    {
        static readonly string[] labels = {"32","64","125","250","500","1к","2к","4к","8к","16к"};
        static readonly Typeface regular = new Typeface("Segoe UI");
        static readonly Typeface bold = new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        readonly bool mini;
        readonly string ink;
        int selected=-1, hover=-1;
        bool dragging;
        float[] points = new float[10];
        internal event Action<float[]> Edited;

        internal CurveEditor(float[] curve, bool small=false, string color=Orange)
        {
            mini=small;
            ink=color;
            Height=mini?28:285;
            IsHitTestVisible=Focusable=!small;
            SnapsToDevicePixels=false;
            if(!small)
            {
                AutomationProperties.SetName(this,"Эквалайзер. Стрелки влево и вправо выбирают полосу, вверх и вниз меняют уровень.");
                Cursor=Cursors.Hand;
            }
            Set(curve);
        }
        internal void Set(float[] curve)
        {
            if(!EqCurve.Valid(curve)) return;
            points=(float[])curve.Clone();
            if(!mini) Describe();
            InvalidateVisual();
        }
        void Describe()
        {
            int i=selected>=0?selected:0;
            AutomationProperties.SetHelpText(this,EqCurve.Frequencies[i]+" Гц, "+Value(points[i])+" дБ");
        }
        static string Value(float f) => f>0 ? "+"+f.ToString("0.#") : f<0 ? "−"+(-f).ToString("0.#") : "0";
        double Start=>mini?2:51;
        double End=>Math.Max(Start+1,ActualWidth-(mini?2:25));
        double Top=>mini?1:45;
        double Bottom=>Math.Max(Top+1,ActualHeight-(mini?1:39));
        double X(int i) => Start+(End-Start)*i/9;
        double Y(float value) => Top+(Bottom-Top)*(8-value)/16.0;
        int IndexAt(double x) => Math.Max(0,Math.Min(9,(int)Math.Round((x-Start)*9/(End-Start))));
        void Put(int i, double gain)
        {
            float value=(float)Math.Max(-8,Math.Min(8,Math.Round(gain*2,MidpointRounding.AwayFromZero)/2));
            if(i<0||i>=10||points[i]==value)return;
            points[i]=value;
            Describe(); InvalidateVisual();
            Edited?.Invoke((float[])points.Clone());
        }

        void Drag(Point p) { Put(selected,8-16*(p.Y-Top)/(Bottom-Top)); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            var p=e.GetPosition(this);
            if(p.X<Start-20 || p.X>End+20)return;
            Focus();
            selected=IndexAt(p.X);
            if (e.ClickCount>=2) { Put(selected,0); dragging=false; }
            else if (p.Y>=Top-13 && p.Y<=Bottom+13)
            { dragging=CaptureMouse();Drag(p); }
            InvalidateVisual();e.Handled=true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p=e.GetPosition(this);
            if(dragging && e.LeftButton==MouseButtonState.Pressed) Drag(p);
            int wanted=(p.X>=Start-20&&p.X<=End+20)?IndexAt(p.X):-1;
            if(wanted!=hover){hover=wanted;InvalidateVisual();}
        }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if(!IsKeyboardFocused || hover<0) return;
            selected=hover;
            Put(selected,points[selected]+.5*Math.Sign(e.Delta));e.Handled=true;
        }
        protected override void OnLostMouseCapture(MouseEventArgs e) {dragging=false;InvalidateVisual();}
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if(dragging){dragging=false; ReleaseMouseCapture();e.Handled=true;}
        }
        protected override void OnMouseLeave(MouseEventArgs e) {hover=-1;InvalidateVisual();}
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { if(selected<0)selected=0; Describe();InvalidateVisual(); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) {InvalidateVisual();}
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(selected<0)selected=0;
            switch(e.Key)
            {
                case Key.Left: selected=Math.Max(0,selected-1);break;
                case Key.Right: selected=Math.Min(9,selected+1);break;
                case Key.Up: Put(selected,points[selected]+.5);break;
                case Key.Down: Put(selected,points[selected]-.5);break;
                case Key.Home: case Key.Delete: Put(selected,0);break;
                default: return;
            }
            hover=-1; Describe(); InvalidateVisual();e.Handled=true;
        }

        void Label(DrawingContext dc,string value,double x,double y,string color,bool emphasis=false,double size=13)
        {
            var formatted=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                emphasis?bold:regular,size,B(color),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(formatted,new Point(x-formatted.Width*.5,y-formatted.Height*.5));
        }
        StreamGeometry Shape(bool area)
        {
            var g=new StreamGeometry();
            using(var c=g.Open())
            {
                c.BeginFigure(new Point(X(0),Y(points[0])),area,area);
                for(int i=0;i<9;i++)
                {
                    double y0=Y(points[i]), y1=Y(points[i+1]), x0=X(i), x1=X(i+1);
                    double dy=y1-y0;
                    double prev=i==0?dy:y0-Y(points[i-1]);
                    double next=i==8?dy:Y(points[i+2])-y1;
                    double m1=prev*dy<=0?0:2*prev*dy/(prev+dy);
                    double m2=next*dy<=0?0:2*next*dy/(next+dy);
                    c.BezierTo(new Point(x0+(x1-x0)/3,y0+m1/3),new Point(x1-(x1-x0)/3,y1-m2/3),
                        new Point(x1,y1),true,true);
                }
                if(area)
                {
                    c.LineTo(new Point(End,Bottom),false,false);
                    c.LineTo(new Point(Start,Bottom),false,false);
                }
            }
            g.Freeze();return g;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if(ActualWidth<4||ActualHeight<4)return;
            int highlight=dragging ? selected : hover>=0 ? hover : IsKeyboardFocused ? selected : -1;
            if(!mini)
            {
                dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,ActualWidth,ActualHeight));
                for(int i=0;i<=4;i++)
                {
                    int value=8-i*4;
                    double y=Y(value);
                    dc.DrawLine(new Pen(B(i==2?"#59535A":"#33353D"),i==2?1.1:0.8),
                        new Point(Start,y),new Point(End,y));
                    Label(dc,Value(value),17,y,Dim,false,12.5);
                }
                Label(dc,"дБ",17,13,Dim,false,12.5);
                Label(dc,"Гц",17,Bottom+24,Dim,false,12.5);
                for(int i=0;i<=9;i++)
                {
                    double x=X(i);
                    bool active=i==highlight;
                    if(active)dc.DrawRoundedRectangle(B("#0DFF783C"),null,new Rect(x-17,Top-12,34,Bottom-Top+24),9,9);
                    dc.DrawLine(new Pen(B(active?"#9E5D39":"#32343A"),1),new Point(x,Top),new Point(x,Bottom));
                    if(active)dc.DrawRoundedRectangle(B(Soft),null,new Rect(x-22,0,44,27),7,7);
                    Label(dc,Value(points[i]),x,13,active?Orange:points[i]!=0?"#FFA473":Muted,true,13.5);
                    Label(dc,labels[i],x,Bottom+24,active?Orange:Muted,active,13);
                }
                var shade=new LinearGradientBrush(B("#60FF762F").Color,B("#02FF762F").Color,90);
                dc.DrawGeometry(shade,null,Shape(true));
            }
            var pen=new Pen(B(ink),mini?1.85:2.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            dc.DrawGeometry(null,pen,Shape(false));
            if(mini)return;
            for(int i=0;i<10;i++)
            {
                var p=new Point(X(i),Y(points[i]));
                bool active=i==highlight;
                if(active)dc.DrawEllipse(B("#33FF7B40"),null,p,14,14);
                dc.DrawEllipse(B(active?Bright:"#242026"),new Pen(B(active?"#FFE3D3":Orange),2.35),p,active?7:5.7,active?7:5.7);
            }
        }
    }
}

