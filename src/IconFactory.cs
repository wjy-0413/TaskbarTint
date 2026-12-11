using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace TaskbarTint
{
    /// <summary>运行时生成多尺寸图标，免去外部 ico 资源。</summary>
    internal static class IconFactory
    {
        private static Icon _cached;

        public static Icon AppIcon
        {
            get
            {
                if (_cached == null) _cached = Build(new[] { 16, 20, 24, 32, 40, 48, 64, 256 });
                return _cached;
            }
        }

        public static Bitmap RenderBitmap(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                var bounds = new RectangleF(0.5f, 0.5f, size - 1f, size - 1f);
                float radius = size * 0.235f;

                using (var path = Rounded(bounds, radius))
                using (var brush = new LinearGradientBrush(
                    bounds,
                    Color.FromArgb(0x4C, 0x8D, 0xFF),
                    Color.FromArgb(0x7A, 0x5C, 0xFF),
                    55f))
                {
                    g.FillPath(brush, path);
                }

                // 任务栏横条（贴底，读起来像任务栏而不是嘴）
                var bar = new RectangleF(size * 0.16f, size * 0.72f, size * 0.68f, size * 0.11f);
                using (var brush = new SolidBrush(Color.FromArgb(244, 255, 255, 255)))
                using (var path = Rounded(bar, size * 0.045f))
                {
                    g.FillPath(brush, path);
                }

                // 横条上方三个小图标点
                if (size >= 24)
                {
                    using (var brush = new SolidBrush(Color.FromArgb(165, 255, 255, 255)))
                    {
                        float d = size * 0.068f;
                        float y = size * 0.50f;
                        FillRounded(g, brush, new RectangleF(size * 0.255f, y, d, d), d * 0.42f);
                        FillRounded(g, brush, new RectangleF(size * 0.376f, y, d, d), d * 0.42f);
                        FillRounded(g, brush, new RectangleF(size * 0.497f, y, d, d), d * 0.42f);
                    }
                }

                // 内描边
                using (var pen = new Pen(Color.FromArgb(64, 255, 255, 255), Math.Max(1f, size * 0.02f)))
                using (var path = Rounded(new RectangleF(0.5f, 0.5f, size - 1f, size - 1f), radius))
                {
                    g.DrawPath(pen, path);
                }
            }

            return bmp;
        }

        private static void FillRounded(Graphics g, Brush brush, RectangleF rect, float radius)
        {
            using (var path = Rounded(rect, radius)) g.FillPath(brush, path);
        }

        internal static GraphicsPath Rounded(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            if (d <= 0.1f)
            {
                path.AddRectangle(rect);
                return path;
            }

            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private static Icon Build(int[] sizes)
        {
            using (var ms = new MemoryStream())
            {
                WriteIco(ms, sizes);
                ms.Position = 0;
                return new Icon(ms, 32, 32);
            }
        }

        /// <summary>把同一套图标写成标准 .ico 文件（给 exe 的资源图标用）。</summary>
        public static void SaveIco(string path)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            using (var fs = File.Create(path))
            {
                WriteIco(fs, sizes);
            }
        }

        private static void WriteIco(Stream output, int[] sizes)
        {
            var frames = new List<byte[]>(sizes.Length);
            foreach (int size in sizes)
            {
                using (var bmp = RenderBitmap(size))
                using (var ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    frames.Add(ms.ToArray());
                }
            }

            using (var writer = new BinaryWriter(output, System.Text.Encoding.UTF8, true))
            {
                writer.Write((short)0);
                writer.Write((short)1);
                writer.Write((short)frames.Count);

                int offset = 6 + 16 * frames.Count;
                for (int i = 0; i < frames.Count; i++)
                {
                    int size = sizes[i];
                    writer.Write((byte)(size >= 256 ? 0 : size));
                    writer.Write((byte)(size >= 256 ? 0 : size));
                    writer.Write((byte)0);
                    writer.Write((byte)0);
                    writer.Write((short)1);
                    writer.Write((short)32);
                    writer.Write(frames[i].Length);
                    writer.Write(offset);
                    offset += frames[i].Length;
                }

                foreach (byte[] frame in frames) writer.Write(frame);
                writer.Flush();
            }
        }

        public static void Dispose()
        {
            if (_cached != null)
            {
                _cached.Dispose();
                _cached = null;
            }
        }
    }
}
