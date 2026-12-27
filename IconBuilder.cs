#if ICON
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
internal static class IconBuilder
{
    public static void Main(string[] args)
    {
        var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
        var pngs = new List<byte[]>();
        foreach (var size in sizes)
        {
            using (var img = new Bitmap(size,size,PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(img))
            using (var path = new GraphicsPath())
            using (var brush = new LinearGradientBrush(new Rectangle(0,0,100,100), Color.FromArgb(255,146,67), Color.FromArgb(255,80,23), 58f))
            using (var pen = new Pen(Color.FromArgb(26,20,17), 8.4f){ StartCap=LineCap.Round,EndCap=LineCap.Round })
            using (var stream = new MemoryStream())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(size/100f,size/100f);
                path.AddArc(2,2,44,44,180,90);
                path.AddArc(54,2,44,44,270,90);
                path.AddArc(54,54,44,44,0,90);
                path.AddArc(2,54,44,44,90,90);
                path.CloseFigure();
                g.FillPath(brush,path);
                int[] heights = { 14,33,55,33,14 };
                for (int i=0;i<5;i++) g.DrawLine(pen,20+i*15,50-heights[i]/2f,20+i*15,50+heights[i]/2f);
                img.Save(stream,ImageFormat.Png);
                pngs.Add(stream.ToArray());
            }
        }
        using (var w = new BinaryWriter(File.Create(args[0])))
        {
            w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
            int offset = 6 + 16*sizes.Length;
            for (int i=0;i<sizes.Length;i++)
            {
                w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((ushort)0);
                w.Write((ushort)1); w.Write((ushort)32);
                w.Write(pngs[i].Length); w.Write(offset);
                offset += pngs[i].Length;
            }
            foreach(var png in pngs) w.Write(png);
        }
    }
}
#endif

