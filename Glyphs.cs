using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WaveStudio
{
    internal static class Glyphs
    {
        // A consistent 24-unit line grid keeps all controls optically aligned.
        static readonly Dictionary<string,string> Paths = new Dictionary<string,string>() {
            {"overview", "M4,3.5 H9 Q10,3.5 10,4.5 V10 H4.5 Q3.5,10 3.5,9 V4.5 Q3.5,3.5 4,3.5 Z M14,4.5 Q14,3.5 15,3.5 H19.5 Q20.5,3.5 20.5,4.5 V9 Q20.5,10 19.5,10 H14 Z M3.5,15 Q3.5,14 4.5,14 H10 V19.5 Q10,20.5 9,20.5 H4.5 Q3.5,20.5 3.5,19.5 Z M14,14 H19.5 Q20.5,14 20.5,15 V19.5 Q20.5,20.5 19.5,20.5 H15 Q14,20.5 14,19.5 Z"},
            {"eq", "M5,3 V12 M5,17 V21 M12,3 V7 M12,12 V21 M19,3 V14 M19,19 V21 M2.7,14.5 A2.3,2.3 0 1 0 7.3,14.5 A2.3,2.3 0 1 0 2.7,14.5 M9.7,9.5 A2.3,2.3 0 1 0 14.3,9.5 A2.3,2.3 0 1 0 9.7,9.5 M16.7,16.5 A2.3,2.3 0 1 0 21.3,16.5 A2.3,2.3 0 1 0 16.7,16.5"},
            {"touch", "M8.6,12.6 V7.9 A1.65,1.65 0 0 1 11.9,7.9 V12 M11.9,10.5 A1.6,1.6 0 0 1 15.1,10.5 V12.3 M15.1,11.6 A1.6,1.6 0 0 1 18.3,11.6 V13 M18.3,13 A1.5,1.5 0 0 1 21.3,13 V15.4 Q21,19.4 18.6,21 H10 Q8,20 4.5,15.6 C3,13.6 5,12 6.7,13.4 L8.6,15 V11 M5.7,9.6 A5,5 0 1 1 15.1,7.1"},
            {"find", "M12,1.8 V5.1 M12,18.9 V22.2 M1.8,12 H5.1 M18.9,12 H22.2 M3.9,12 A8.1,8.1 0 1 1 20.1,12 A8.1,8.1 0 1 1 3.9,12 M9.3,12 A2.7,2.7 0 1 1 14.7,12 A2.7,2.7 0 1 1 9.3,12"},
            {"pin", "M4,10 A8,8 0 0 1 20,10 Q20,15 12,22 Q4,15 4,10 Z M9.3,10 A2.7,2.7 0 1 0 14.7,10 A2.7,2.7 0 1 0 9.3,10"},
            {"gear","M10,2 H14 L14.8,4.7 L17,5.9 L19.7,5.3 L21.7,8.7 L19.8,10.7 V13.2 L21.7,15.3 L19.7,18.7 L17,18.1 L14.8,19.3 L14,22 H10 L9.2,19.3 L7,18.1 L4.3,18.7 L2.3,15.3 L4.2,13.2 V10.7 L2.3,8.7 L4.3,5.3 L7,5.9 L9.2,4.7 Z M8.6,12 A3.4,3.4 0 1 0 15.4,12 A3.4,3.4 0 1 0 8.6,12"},
            {"help", "M2.5,12 A9.5,9.5 0 1 0 21.5,12 A9.5,9.5 0 1 0 2.5,12 M9.1,9.3 C9.8,5.6 15.4,6.4 15.1,9.6 C14.9,11.7 12,11.9 12,14.1 M12,17 V17.2"},
            {"info", "M2.5,12 A9.5,9.5 0 1 0 21.5,12 A9.5,9.5 0 1 0 2.5,12 M12,10.5 V16.6 M12,7.1 V7.3"},
            {"bluetooth", "M5.5,6 L18.2,17.3 L11.2,22 V2 L18.2,6.7 L5.5,18"},
            {"power", "M12,2.2 V11.5 M6.9,5.2 A8.8,8.8 0 1 0 17.1,5.2"},
            {"refresh", "M20.3,9.7 A8.5,8.5 0 0 0 4.4,8.2 M20.3,4.5 V9.7 H15.1 M3.7,14.3 A8.5,8.5 0 0 0 19.6,15.8 M3.7,19.5 V14.3 H8.9"},
            {"volume", "M2.4,9 H6.5 L11.5,4.8 V19.2 L6.5,15 H2.4 Z M15,8.6 Q18.3,12 15,15.4 M18,5.5 Q24.2,12 18,18.5"},
            {"mute", "M2.4,9 H6.5 L11.5,4.8 V19.2 L6.5,15 H2.4 Z M15.8,9 L21.8,15 M15.8,15 L21.8,9"},
            {"wave", "M2,10 V14 M6,6 V18 M10,3 V21 M14,8 V16 M18,5 V19 M22,10 V14"},
            {"sound", "M2.3,12 H5.8 L8.4,4.2 L12.3,20 L15.8,7 L18,12 H21.7"},
            {"headphones", "M3,15 V11 A9,9 0 0 1 21,11 V15 M3,14 Q3,12 5,12 H7.2 Q8,12 8,13 V19 Q8,20.4 6.8,20.4 H6 Q3,20.4 3,17.1 Z M21,14 Q21,12 19,12 H16.8 Q16,12 16,13 V19 Q16,20.4 17.2,20.4 H18 Q21,20.4 21,17.1 Z"},
            {"off", "M3.4,12 A8.6,8.6 0 1 0 20.6,12 A8.6,8.6 0 1 0 3.4,12 M6,6 L18,18"},
            {"ambient", "M5.6,4.4 C0.3,8.1 0.3,15.9 5.6,19.6 M8.2,7.6 C5.1,10.1 5.1,13.9 8.2,16.4 M18.4,4.4 C23.7,8.1 23.7,15.9 18.4,19.6 M15.8,7.6 C18.9,10.1 18.9,13.9 15.8,16.4 M12,9.5 V14.5"},
            {"talk", "M2.4,10 C2.4,5.8 6.2,3.4 10.4,3.4 C14.8,3.4 18.1,6.1 18.1,10 C18.1,14.7 13,17.6 7.4,16.3 L3,18.3 L4.1,14.2 Q2.4,12.4 2.4,10 Z M20.7,10.2 C22,13 21.6,15.4 20,17.6 L21.1,20.9 L17.2,19.3 Q14.3,20.1 11.6,18.8 M6.3,10 h.15 M10.2,10 h.15 M14,10 h.15"},
            {"smart", "M4.5,4 H19.5 Q21.5,4 21.5,6 V15 Q21.5,17 19.5,17 H4.5 Q2.5,17 2.5,15 V6 Q2.5,4 4.5,4 Z M9.8,7.6 L15,10.5 L9.8,13.4 Z M8,21 H16"},
            {"video", "M3,6 Q3,4.4 5,4.4 H19 Q21,4.4 21,6 V18 Q21,19.6 19,19.6 H5 Q3,19.6 3,18 Z M10,8.4 L15.4,12 L10,15.6 Z"},
            {"music", "M9,17.2 V5.2 L20,3 V15 M9,9 L20,6.8 M9,17.2 A3.2,2.6 0 1 0 2.6,17.9 A3.2,2.6 0 1 0 9,17.2 M20,15 A3.2,2.6 0 1 0 13.6,15.7 A3.2,2.6 0 1 0 20,15"},
            {"mic", "M8.6,5.6 A3.4,3.4 0 1 1 15.4,5.6 V11.7 A3.4,3.4 0 1 1 8.6,11.7 Z M5.1,10.7 V11.8 A6.9,6.9 0 0 0 18.9,11.8 V10.7 M12,19 V22 M9.2,22 H14.8"},
            {"phone", "M3,4 L5.2,2.4 Q6.3,1.7 7,3 L9.4,7.3 Q9.8,8.2 9.1,8.9 L7.8,10.2 Q9.8,14 13.8,16.2 L15.2,14.8 Q15.9,14.1 17,14.7 L21,17 Q22,17.6 21.5,18.8 L20,21 Q19.3,22 16.9,21.4 Q5.4,18.7 2.5,7 Q2,5.1 3,4 Z"},
            {"shield", "M12,2.4 Q16.6,5.2 20,5.6 V11 Q19.8,17.8 12,21.7 Q4.2,17.8 4,11 V5.6 Q7.4,5.2 12,2.4 Z M8.7,11.7 L11.2,14.2 L15.8,9.7"},
            {"time", "M2.6,12 A9.4,9.4 0 1 1 21.4,12 A9.4,9.4 0 1 1 2.6,12 M12,6.3 V12 L15.8,14.3"},
            {"check", "M4.5,12.5 L9.3,17.2 L19.8,6.8"},
            {"right", "M9,5.7 L15.3,12 L9,18.3"},
            {"down", "M5.7,9 L12,15.3 L18.3,9"},
            {"arrow", "M5,19 L18.7,5.3 M6,5.3 H18.7 V18"},
            {"close", "M5,5 L19,19 M5,19 L19,5"},
            {"min", "M4.5,12 H19.5"},
            {"max", "M5,5 H19 V19 H5 Z"},
            {"restore", "M4,8 H16 V20 H4 Z M8,8 V4 H20 V16 H16"},
            {"plus", "M4.5,12 H19.5 M12,4.5 V19.5"},
            {"save", "M6,3 H15 L20.5,8.2 V19 Q20.5,21 18.5,21 H5.5 Q3.5,21 3.5,19 V5 Q3.5,3 6,3 Z M8,3 V9 H15 V3 M8,21 V14 H16 V21"},
            {"trash", "M3.5,6.5 H20.5 M9,6 V3 H15 V6 M5.6,6.5 L6.6,20 Q6.7,21 8,21 H16 Q17.3,21 17.4,20 L18.4,6.5 M10,10 V17 M14,10 V17"},
            {"stop", "M5,5 H19 V19 H5 Z"},
            {"warning", "M10.5,4.2 Q12,1.5 13.5,4.2 L21.5,18 Q22.8,20.3 19.8,20.3 H4.2 Q1.2,20.3 2.5,18 Z M12,9 V13.4 M12,16.7 V16.8"},
            {"window", "M3,4 H21 V20 H3 Z M3,9 H21 M8,9 V20"},
            {"bolt", "M13,2 L4,13 H11 L10,22 L20,10 H13 Z"},
            {"book", "M12,6 Q7.2,3.3 2.4,4.8 V19 Q7.2,17.4 12,20 Q16.8,17.4 21.6,19 V4.8 Q16.8,3.3 12,6 Z M12,6 V20"},
            {"disconnect", "M5.5,6 L18.2,17.3 L11.2,22 V12 M11.2,7 V2 L18.2,6.7 L15.4,9 M5.5,18 L9,14.5 M2.5,2.5 L21.5,21.5"},
            {"bell","M5,10 A7,7 0 0 1 19,10 V14.3 L21,17 H3 L5,14.3 Z M9.4,20 C10.6,22 13.4,22 14.6,20"}
        };
        static readonly Dictionary<string,Geometry> Shapes = new Dictionary<string, Geometry>();
        internal static ImageSource TaskbarGlyph(string name)
        {
            var drawing=new DrawingGroup();
            using(var dc=drawing.Open())
            {
                dc.DrawRoundedRectangle(UI.B("#24252A"),null,new Rect(0,0,28,28),6,6);
                dc.PushTransform(new TranslateTransform(2,2));
                var pen=new Pen(UI.B("#FF975E"),2.25){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
                dc.DrawGeometry(null,pen,Geometry.Parse(Paths[name]));
                dc.Pop();
            }
            drawing.Freeze();
            var image=new DrawingImage(drawing);image.Freeze();return image;
        }
        internal static FrameworkElement Icon(string id, double size, string color, double stroke = 1.8)
        {
            if (!Shapes.TryGetValue(id, out Geometry geo))
            {
                geo = Geometry.Parse(Paths[id]);
                geo.Freeze(); Shapes[id] = geo;
            }
            var path = new Path { Data = geo, Stroke = UI.B(color), StrokeThickness = stroke,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            var area = new Canvas { Width = 24, Height = 24 };
            area.Children.Add(path);
            return new Viewbox { Width = size, Height = size, Child = area, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        }
    }
}

