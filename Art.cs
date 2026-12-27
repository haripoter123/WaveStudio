using System;
using System.Windows;
using System.Windows.Media;
using static WaveStudio.UI;

namespace WaveStudio
{
    internal sealed class SoundField : FrameworkElement
    {
        readonly bool showPair;
        internal SoundField(bool pair = true)
        {
            showPair = pair;
            IsHitTestVisible = false;
            SnapsToDevicePixels = false;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }
        static Color C(string s) => B(s).Color;
        static RadialGradientBrush Glow(string centre, string middle, string outside, double x,double y,double rx,double ry)
        {
            return new RadialGradientBrush(new GradientStopCollection {
                new GradientStop(C(centre),0),
                new GradientStop(C(middle),0.53),
                new GradientStop(C(outside),1)
            }) {Center=new Point(x,y),GradientOrigin=new Point(x,y),RadiusX=rx,RadiusY=ry};
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth, h=ActualHeight;
            if (w<1 || h<1) return;
            Rect bounds = new Rect(0,0,w,h);
            dc.PushClip(new RectangleGeometry(bounds,19,19));
            var baseColor = new LinearGradientBrush(new GradientStopCollection {
                new GradientStop(C("#1E1F24"),0), new GradientStop(C("#201E21"),0.33),
                new GradientStop(C("#34241F"),0.76),new GradientStop(C("#251C1C"),1)
            },13);
            dc.DrawRectangle(baseColor,null,bounds);
            dc.DrawRectangle(Glow("#D1FD9660","#687E4029","#00593524",.75,.45,.42,.99),null,bounds);
            dc.DrawRectangle(Glow("#72FF7533","#33FF7232","#00FF6B2C",.95,.74,.35,.59),null,bounds);
            dc.DrawRectangle(Glow("#5022222A","#15111214","#00111214",.35,.8,.4,.8),null,bounds);
            // Layered Bézier curves, drawn at the current DPI rather than stretched from a texture.
            for(int i=0; i<=38; i++)
            {
                double t=i/38.0;
                double bend=Math.Sin(t*Math.PI);
                var curve=new StreamGeometry();
                using(var c=curve.Open())
                {
                    c.BeginFigure(new Point(w*.20,h*(1.26-t*.64)),false,false);
                    c.BezierTo(new Point(w*.39,h*(1.11-t*.26)),new Point(w*.405,h*(-.36+1.72*t)),new Point(w*.60,h*(.41+t*.36)),true,true);
                    c.BezierTo(new Point(w*.754,h*(1.06-.36*t)),new Point(w*.83,h*(.68-t*.97)),new Point(w*1.08,h*(-.26+t*1.14)),true,true);
                }
                curve.Freeze();
                var line = new LinearGradientBrush(new GradientStopCollection {
                    new GradientStop(C("#00FC6D25"),0.13),
                    new GradientStop(C("#22FF7A3A"),0.25),
                    new GradientStop(C("#D7FF8852"),0.47),
                    new GradientStop(C("#71FFB98A"),0.69),
                    new GradientStop(C("#EFFF8C51"),0.87),
                    new GradientStop(C("#6AFF733B"),1)
                },0);
                dc.PushOpacity(0.32+0.61*Math.Pow(1-t,2)+0.03*bend);
                dc.DrawGeometry(null,new Pen(line,i==0?1.55:0.8),curve);
                dc.Pop();
            }
            dc.DrawRectangle(new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(C("#30101114"),0), new GradientStop(C("#00101114"),.46),
                new GradientStop(C("#00101114"),.75),new GradientStop(C("#49101114"),1)
            },90),null,bounds);
            if(showPair)
            {
                double size=Math.Min(w*.49,h*1.99);
                double centreX=w*.746, centreY=h*.488;
                var shadow=Glow("#A3050508","#49050508","#00050508",.5,.5,.5,.5);
                foreach(int direction in new[]{-1,1})
                    dc.DrawEllipse(shadow,null,new Point(centreX+direction*size*.214,centreY+size*.191),size*.225,size*.051);
                dc.DrawImage(Picture("buds.png"),new Rect(centreX-size/2,centreY-size/2,size,size));
            }
            dc.Pop();
        }
    }

    internal sealed class Battery : FrameworkElement
    {
        int? percent;
        bool charging;
        internal Battery() { Width=28; Height=16; VerticalAlignment=VerticalAlignment.Center; }
        internal void Update(int? value, bool onCharge)
        {
            percent=value; charging=onCharge; InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc)
        {
            var stroke=B(!percent.HasValue? Dim : percent<=15?Danger:percent<=30?"#FFC063":Mint);
            dc.DrawRoundedRectangle(null,new Pen(stroke,1.4),new Rect(1,1.6,23,12.8),3,3);
            dc.DrawRoundedRectangle(stroke,null,new Rect(25.7,5.4,1.9,5.2),.9,.9);
            if(percent.HasValue && percent>0)
                dc.DrawRoundedRectangle(stroke,null,new Rect(3.3,3.9,18.4*percent.Value/100.0,8.2),1.1,1.1);
            if(charging) dc.DrawGeometry(B(Dark),null,Geometry.Parse("M14,2.8 L8.5,8.7 H12 L11.2,13.2 L16.8,7.1 H13.3Z"));
        }
    }
}

