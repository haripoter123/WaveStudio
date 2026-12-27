using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace WaveStudio
{
    internal static class UI
    {
        internal const string Back = "#101114", Rail = "#15161A", Card = "#1A1B20", Hi = "#24262C",
            Edge = "#2A2C33", Line = "#35373F", Text = "#F5F5F7", Muted = "#ACADB8", Dim = "#90939F",
            Orange = "#FF8247", Bright = "#FF7336", Soft = "#3B261F", Mint = "#72DDB2",
            Danger = "#FF877A", Dark = "#1D130D", Clear = "#00000000";
        static readonly Dictionary<string,SolidColorBrush> brushes = new Dictionary<string,SolidColorBrush>();
        internal static SolidColorBrush B(string color)
        {
            if (!brushes.TryGetValue(color, out SolidColorBrush brush))
            {
                brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
                brush.Freeze(); brushes[color] = brush;
            }
            return brush;
        }
        static readonly Dictionary<string,BitmapSource> pictures = new Dictionary<string,BitmapSource>();

        internal static System.IO.Stream Resource(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        internal static BitmapSource Picture(string name)
        {
            if (pictures.TryGetValue(name, out BitmapSource image)) return image;
            if (name == "Wave.ico")
            {
                using (var s = Resource(name))
                    image = BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames.OrderByDescending(i=>i.PixelWidth).First();
            }
            else
            {
                using (var s = Resource(name))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = s; bitmap.EndInit(); bitmap.Freeze();
                    image = bitmap;
                }
            }
            image.Freeze();
            pictures[name] = image;
            return image;
        }
        internal static Image Photo(string source, double size, int side = -1)
        {
            BitmapSource image = Picture(source);
            if (side >= 0)
            {
                var clipped = new CroppedBitmap(image, new Int32Rect(side == 0 ? 40 : 810,435,754,730));
                clipped.Freeze();
                image = clipped;
            }
            var result = new Image {Source = image, Width = size, Height = size, Stretch = Stretch.Uniform, IsHitTestVisible = false};
            RenderOptions.SetBitmapScalingMode(result, BitmapScalingMode.HighQuality);
            return result;
        }

        internal static T M<T>(this T c, double left=0, double top=0, double right=0, double bottom=0) where T:FrameworkElement
        { c.Margin = new Thickness(left,top,right,bottom); return c; }
        internal static T Align<T>(this T c, HorizontalAlignment h, VerticalAlignment v=VerticalAlignment.Center) where T:FrameworkElement
        { c.HorizontalAlignment = h; c.VerticalAlignment = v; return c; }
        internal static T AddTo<T>(this T c, Panel parent, int column=0, int row=0, int span=1) where T:UIElement
        {
            if (column != 0) Grid.SetColumn(c,column);
            if (row != 0) Grid.SetRow(c,row);
            if (span != 1) Grid.SetColumnSpan(c,span);
            parent.Children.Add(c);
            return c;
        }
        internal static void Show(this UIElement element, bool visible)
        { element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed; }
        internal static Grid Columns(params double[] widths)
        {
            var grid = new Grid();
            foreach (double width in widths)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = Len(width) });
            return grid;
        }
        internal static Grid Rows(params double[] heights)
        {
            var grid = new Grid();
            foreach (double height in heights)
                grid.RowDefinitions.Add(new RowDefinition { Height = Len(height) });
            return grid;
        }
        static GridLength Len(double v) => v == 0 ? GridLength.Auto : v < 0 ? new GridLength(-v, GridUnitType.Star) : new GridLength(v);

        internal static StackPanel V(params UIElement[] children)
        {
            var v = new StackPanel();
            foreach(var child in children) if(child != null) v.Children.Add(child);
            return v;
        }
        internal static StackPanel H(params UIElement[] children)
        {
            var h = V(children); h.Orientation = Orientation.Horizontal; h.VerticalAlignment = VerticalAlignment.Center;
            return h;
        }
        internal static TextBlock Txt(string value, double size=14, string color=Text, bool strong=false, bool wrap=false)
        {
            return new TextBlock { Text = value, FontSize = size, Foreground = B(color), FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };
        }
        internal static Border Box(UIElement child, string bg=Card, double round=17, string edge=Edge, double pad=0)
        {
            return new Border { CornerRadius = new CornerRadius(round), BorderBrush = B(edge), BorderThickness = new Thickness(edge == Clear ? 0 : 1),
                Background = B(bg), Padding = new Thickness(pad), Child = child };
        }
        internal static Border Plate(UIElement child, double pad=22)
        {
            return Box(child,Card,18,Edge,pad);
        }
        internal static Border Rule() => new Border { Height = 1, Background = B(Edge) };
        internal static Ellipse Dot(string color, double size=7) => new Ellipse { Fill=B(color), Width=size, Height=size, VerticalAlignment=VerticalAlignment.Center };

        internal static Button ButtonOf(object content, Action click=null, string bg=Clear, double radius=10, string border=Clear, double height=0)
        {
            var btn = new Button { Content = content, Background = B(bg), BorderBrush = B(border), BorderThickness = new Thickness(border==Clear ? 0 : 1),
                Tag = new CornerRadius(radius), Cursor = Cursors.Hand, Padding = new Thickness(0),
                Style = (Style)Application.Current.Resources["WaveButton"], Foreground = B(Text) };
            if (height > 0) btn.Height = height;
            if (click != null) btn.Click += (s,e) => click();
            return btn;
        }

        internal static Button ActionButton(string text, Action click, string icon=null, bool primary=false, double height=42)
        {
            string color = primary ? Dark : Text;
            FrameworkElement content = Txt(text,14,color,true);
            if (icon != null) content = H(Glyphs.Icon(icon,18,color,2).M(0,0,8), content);
            var b = ButtonOf(content, click, primary ? Bright : Hi,11,primary? Clear : Line,height);
            b.Padding = new Thickness(16,0,16,0);
            AutomationProperties.SetName(b,text);
            return b;
        }
        internal static Button IconButton(string glyph, string hint, Action click, double size=36, string color=Muted, string bg=Clear, double icon=19)
        {
            var btn = ButtonOf(Glyphs.Icon(glyph,icon,color), click, bg,9,Clear,size);
            btn.Width = size; btn.ToolTip = hint; AutomationProperties.SetName(btn,hint);
            return btn;
        }
        internal static StackPanel Heading(string icon, string title, double size=18)
        {
            return H(Glyphs.Icon(icon,size+4,Orange).M(0,1,10), Txt(title,size,Text,true));
        }

        internal static Button Toggle(string name, Action action)
        {
            var b = ButtonOf(null, action, Clear,14,Clear,26);
            b.Width = 44;
            AutomationProperties.SetName(b,name);
            PaintToggle(b,null);
            return b;
        }
        internal static void PaintToggle(Button b, bool? on)
        {
            b.Background = B(on == true ? Bright : "#41434D");
            var knob = Dot(on == true ? Dark : Text,18);
            knob.HorizontalAlignment = on == true ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            b.Content = knob.M(4,0,4);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.IsEnabled = on.HasValue;
            AutomationProperties.SetHelpText(b,on==true?"Включено":on==false?"Выключено":"Нет данных");
        }
        internal static FrameworkElement SmallPill(string label, string fg=Muted, string bg=Hi)
        {
            var tag = Box(Txt(label,12.5,fg,true),bg,8,Clear);
            tag.Padding = new Thickness(10,5,10,5);
            return tag;
        }
        internal static FrameworkElement Checkmark()
        {
            var m = Box(Glyphs.Icon("check",14,Dark,2.7),Orange,10,Clear);
            m.Width=19; m.Height=19;
            return m;
        }
    }

    internal sealed class Segments
    {
        readonly Button[] buttons;
        readonly string[] labels;
        readonly string[] glyphs;
        internal readonly Border Root;
        internal Segments(string[] options, Action<int> select, string[] icons=null, double height=46)
        {
            var panel = new UniformGrid { Rows = 1, Columns = options.Length };
            buttons = new Button[options.Length]; labels = options; glyphs = icons;
            for(int i=0;i<buttons.Length;i++)
            {
                int k=i;
                buttons[i] = UI.ButtonOf(null,()=>select(k),UI.Clear,9);
                AutomationProperties.SetName(buttons[i],labels[i]);
                buttons[i].AddTo(panel);
            }
            Root = UI.Box(panel,"#101115",12,"#2B2D34",4);
            Root.Height=height;
            Paint(null,false);
        }
        internal void Paint(int? index, bool enabled)
        {
            for(int i=0;i<buttons.Length;i++)
            {
                bool selected = i==index;
                var color=selected ? UI.Text : UI.Muted;
                var b=buttons[i];
                b.IsEnabled=enabled;
                b.Background=UI.B(selected ? "#38393F" : UI.Clear);
                var label=UI.Txt(labels[i],14,color,selected);
                b.Content=glyphs!=null&&glyphs[i]!=null ? (object)UI.H(Glyphs.Icon(glyphs[i],17,selected ? UI.Orange : UI.Muted).M(0,0,7),label) : label;
                AutomationProperties.SetHelpText(b,selected?"Выбрано":"");
            }
        }
    }
}

