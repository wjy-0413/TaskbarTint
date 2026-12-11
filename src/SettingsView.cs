using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace TaskbarTint
{
    internal enum UiPart
    {
        None,
        DragWindow,
        Close,
        Tile,
        Swatch,
        CustomTint,
        Slider,
        ToggleMax,
        MaxChip,
        ToggleStart,
        StartChip,
        ToggleStartup,
        Reset,
        Done
    }

    internal struct Hit
    {
        public static readonly Hit Empty = new Hit(UiPart.None, -1, RectangleF.Empty);

        public UiPart Part;
        public int Index;
        public RectangleF Rect;

        public Hit(UiPart part, int index, RectangleF rect)
        {
            Part = part;
            Index = index;
            Rect = rect;
        }

        public bool Same(Hit other)
        {
            return Part == other.Part && Index == other.Index;
        }
    }

    internal sealed class Layout
    {
        public float Width;
        public float Height;
        public RectangleF Title;
        public RectangleF Subtitle;
        public RectangleF Close;
        public RectangleF SectionLook;
        public RectangleF[] Tiles = new RectangleF[5];
        public RectangleF SectionTint;
        public RectangleF[] Swatches = new RectangleF[7];
        public RectangleF CustomTint;
        public RectangleF Slider;
        public RectangleF SectionDyn;
        public RectangleF ToggleMax;
        public RectangleF MaxLabel;
        public RectangleF[] MaxChips = new RectangleF[5];
        public RectangleF ToggleStart;
        public RectangleF StartLabel;
        public RectangleF[] StartChips = new RectangleF[5];
        public RectangleF ToggleStartup;
        public RectangleF StartupLabel;
        public RectangleF Separator;
        public RectangleF Status;
        public RectangleF Hint;
        public RectangleF Done;
        public RectangleF Reset;
    }

    /// <summary>设置面板：全部自绘，视觉风格与深色毛玻璃保持一致。</summary>
    internal sealed class SettingsView : Control
    {
        public const float DesignWidth = 640f;
        public const float DesignHeight = 584f;

        private static readonly Color Accent = Color.FromArgb(0x4C, 0x8D, 0xFF);
        private static readonly Color Accent2 = Color.FromArgb(0x7A, 0x5C, 0xFF);
        private static readonly Color TextPrimary = Color.FromArgb(0xF2, 0xF4, 0xF8);
        private static readonly Color TextSecondary = Color.FromArgb(0x9A, 0xA2, 0xAE);
        private static readonly Color TextMuted = Color.FromArgb(0x6F, 0x77, 0x83);

        private static readonly Color[] TintPresets =
        {
            Color.FromArgb(0x14, 0x14, 0x1A),
            Color.FromArgb(0x1C, 0x1C, 0x24),
            Color.FromArgb(0x2B, 0x2F, 0x36),
            Color.FromArgb(0x12, 0x36, 0x5C),
            Color.FromArgb(0x1E, 0x40, 0x34),
            Color.FromArgb(0x3A, 0x1F, 0x33),
            Color.FromArgb(0x0F, 0x2A, 0x3A)
        };

        private static string _fontFamily;

        private readonly TaskbarTintContext _context;
        private readonly SettingsForm _form;

        private float _scale = 1f;
        private Layout _layout;
        private Font _fTitle;
        private Font _fSub;
        private Font _fSection;
        private Font _fTile;
        private Font _fTileBold;
        private Font _fSmall;
        private Font _fRow;
        private Font _fChip;
        private Font _fStatus;
        private Font _fHint;
        private Font _fButton;
        private Bitmap _wallpaper;
        private Bitmap _wallpaperBlur;

        private Hit _hover = Hit.Empty;
        private Hit _pressed = Hit.Empty;
        private bool _sliderDrag;

        public SettingsView(TaskbarTintContext context, SettingsForm form)
        {
            _context = context;
            _form = form;

            SetStyle(ControlStyles.UserPaint
                     | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.Opaque
                     | ControlStyles.Selectable, true);

            BackColor = Color.FromArgb(0x0D, 0x0E, 0x12);
            Cursor = Cursors.Default;
        }

        private float S(float designUnits)
        {
            return designUnits * _scale;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyScale();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            ApplyScale();
        }

        private void ApplyScale()
        {
            _scale = Native.DpiOf(IsHandleCreated ? Handle : IntPtr.Zero) / 96f;
            DisposeResources();
            CreateResources();
            _layout = null;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeResources();
            base.Dispose(disposing);
        }

        private void DisposeResources()
        {
            Font[] fonts =
            {
                _fTitle, _fSub, _fSection, _fTile, _fTileBold, _fSmall,
                _fRow, _fChip, _fStatus, _fHint, _fButton
            };

            for (int i = 0; i < fonts.Length; i++)
            {
                if (fonts[i] != null) fonts[i].Dispose();
            }

            _fTitle = _fSub = _fSection = _fTile = _fTileBold = _fSmall = null;
            _fRow = _fChip = _fStatus = _fHint = _fButton = null;

            if (_wallpaper != null) { _wallpaper.Dispose(); _wallpaper = null; }
            if (_wallpaperBlur != null) { _wallpaperBlur.Dispose(); _wallpaperBlur = null; }
        }

        private void CreateResources()
        {
            string family = FontFamily;
            _fTitle = new Font(family, S(20f), FontStyle.Bold, GraphicsUnit.Pixel);
            _fSub = new Font(family, S(11f), FontStyle.Regular, GraphicsUnit.Pixel);
            _fSection = new Font(family, S(10.5f), FontStyle.Bold, GraphicsUnit.Pixel);
            _fTile = new Font(family, S(10.5f), FontStyle.Regular, GraphicsUnit.Pixel);
            _fTileBold = new Font(family, S(10.5f), FontStyle.Bold, GraphicsUnit.Pixel);
            _fSmall = new Font(family, S(10f), FontStyle.Regular, GraphicsUnit.Pixel);
            _fRow = new Font(family, S(12f), FontStyle.Regular, GraphicsUnit.Pixel);
            _fChip = new Font(family, S(10f), FontStyle.Regular, GraphicsUnit.Pixel);
            _fStatus = new Font(family, S(10.5f), FontStyle.Regular, GraphicsUnit.Pixel);
            _fHint = new Font(family, S(9.5f), FontStyle.Regular, GraphicsUnit.Pixel);
            _fButton = new Font(family, S(11.5f), FontStyle.Bold, GraphicsUnit.Pixel);

            BuildWallpaper();
        }

        private static string FontFamily
        {
            get
            {
                if (_fontFamily != null) return _fontFamily;

                try
                {
                    using (var collection = new InstalledFontCollection())
                    {
                        foreach (FontFamily family in collection.Families)
                        {
                            if (string.Equals(family.Name, "Microsoft YaHei UI", StringComparison.Ordinal))
                            {
                                _fontFamily = "Microsoft YaHei UI";
                                return _fontFamily;
                            }
                        }
                    }
                }
                catch (Exception) { }

                _fontFamily = "Microsoft YaHei";
                return _fontFamily;
            }
        }

        private void BuildWallpaper()
        {
            int width = Math.Max(8, (int)S(88));
            int height = Math.Max(4, (int)S(40));

            _wallpaper = new Bitmap(width, height);
            using (var g = Graphics.FromImage(_wallpaper))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new LinearGradientBrush(
                    new Rectangle(0, 0, width, height),
                    Color.FromArgb(0x3E, 0x53, 0x80),
                    Color.FromArgb(0x82, 0x4E, 0x69),
                    30f))
                {
                    g.FillRectangle(brush, 0, 0, width, height);
                }

                using (var brush = new SolidBrush(Color.FromArgb(52, 255, 255, 255)))
                {
                    g.FillEllipse(brush, width * 0.5f, -height * 0.35f, width * 0.85f, height);
                }

                using (var brush = new SolidBrush(Color.FromArgb(38, 0, 0, 0)))
                {
                    g.FillEllipse(brush, -width * 0.15f, height * 0.5f, width * 0.6f, height * 0.8f);
                }

                // 细碎纹理：让「透明 / 模糊 / 亚克力」的缩略预览能一眼看出差别
                var random = new Random(20261211);
                using (var brush = new SolidBrush(Color.FromArgb(64, 255, 255, 255)))
                {
                    for (int i = 0; i < 30; i++)
                    {
                        float size = height * (0.05f + (float)random.NextDouble() * 0.13f);
                        g.FillEllipse(brush,
                            (float)random.NextDouble() * width,
                            (float)random.NextDouble() * height,
                            size, size);
                    }
                }

                using (var pen = new Pen(Color.FromArgb(30, 0, 0, 0), Math.Max(1f, S(0.55f))))
                {
                    int step = Math.Max(3, (int)S(2.6f));
                    for (int x = -height; x < width; x += step)
                    {
                        g.DrawLine(pen, x, height, x + height, 0);
                    }
                }
            }

            _wallpaperBlur = new Bitmap(Math.Max(6, width / 10), Math.Max(3, height / 10));
            using (var g = Graphics.FromImage(_wallpaperBlur))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(_wallpaper, 0, 0, _wallpaperBlur.Width, _wallpaperBlur.Height);
            }
        }

        // ---------------- 布局 ----------------

        private Layout BuildLayout()
        {
            float width = Width;
            float height = Height;
            float pad = S(28);
            float content = width - pad * 2;

            var layout = new Layout { Width = width, Height = height };

            layout.Title = new RectangleF(pad, S(18), content - S(60), S(32));
            layout.Subtitle = new RectangleF(pad, S(51), content - S(60), S(18));
            layout.Close = new RectangleF(width - pad - S(30), S(20), S(30), S(30));

            layout.SectionLook = new RectangleF(pad, S(90), content, S(18));

            const float tileWidth = 108f;
            const float tileHeight = 96f;
            const float tileGap = 11f;
            for (int i = 0; i < 5; i++)
            {
                layout.Tiles[i] = new RectangleF(
                    pad + i * S(tileWidth + tileGap),
                    S(112),
                    S(tileWidth),
                    S(tileHeight));
            }

            layout.SectionTint = new RectangleF(pad, S(224), content, S(18));

            const float swatch = 26f;
            const float swatchGap = 10f;
            for (int i = 0; i < TintPresets.Length; i++)
            {
                layout.Swatches[i] = new RectangleF(pad + i * S(swatch + swatchGap), S(246), S(swatch), S(swatch));
            }

            layout.CustomTint = new RectangleF(pad + TintPresets.Length * S(swatch + swatchGap) + S(6), S(246), S(92), S(26));
            layout.Slider = new RectangleF(pad, S(284), content, S(24));

            layout.SectionDyn = new RectangleF(pad, S(330), content, S(18));

            layout.ToggleMax = new RectangleF(width - pad - S(44), S(350), S(44), S(24));
            layout.MaxLabel = new RectangleF(pad, S(352), content - S(60), S(22));

            const float chipWidth = 66f;
            const float chipGap = 8f;
            for (int i = 0; i < 5; i++)
            {
                layout.MaxChips[i] = new RectangleF(pad + i * S(chipWidth + chipGap), S(382), S(chipWidth), S(28));
            }

            layout.ToggleStart = new RectangleF(width - pad - S(44), S(412), S(44), S(24));
            layout.StartLabel = new RectangleF(pad, S(414), content - S(60), S(22));
            for (int i = 0; i < 5; i++)
            {
                layout.StartChips[i] = new RectangleF(pad + i * S(chipWidth + chipGap), S(444), S(chipWidth), S(28));
            }

            layout.ToggleStartup = new RectangleF(width - pad - S(44), S(478), S(44), S(24));
            layout.StartupLabel = new RectangleF(pad, S(480), content - S(60), S(22));

            layout.Separator = new RectangleF(pad, S(508), content, S(1));
            layout.Status = new RectangleF(pad, S(519), content - S(230), S(16));
            layout.Hint = new RectangleF(pad, S(538), content - S(230), S(14));

            layout.Done = new RectangleF(width - pad - S(96), S(514), S(96), S(38));
            layout.Reset = new RectangleF(layout.Done.X - S(12) - S(110), S(514), S(110), S(38));

            return layout;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _layout = null;
            Invalidate();
        }

        // ---------------- 绘制 ----------------

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_layout == null || Math.Abs(_layout.Width - Width) > 0.5f || Math.Abs(_layout.Height - Height) > 0.5f)
            {
                _layout = BuildLayout();
            }

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            PaintBackground(g, _layout);
            PaintHeader(g, _layout);
            PaintLook(g, _layout);
            PaintTint(g, _layout);
            PaintDynamic(g, _layout);
            PaintFooter(g, _layout);
        }

        private void PaintBackground(Graphics g, Layout l)
        {
            var full = new RectangleF(0, 0, l.Width, l.Height);
            using (var brush = new LinearGradientBrush(
                new RectangleF(-40, -40, l.Width + 80, l.Height + 120),
                Color.FromArgb(0x1B, 0x1C, 0x23),
                Color.FromArgb(0x0C, 0x0D, 0x11),
                90f))
            {
                g.FillRectangle(brush, full);
            }

            DrawGlow(g, new PointF(l.Width * 0.10f, l.Height * 0.03f), l.Width * 0.32f, Accent, 30);
            DrawGlow(g, new PointF(l.Width * 0.97f, l.Height * 0.05f), l.Width * 0.24f, Accent2, 24);
        }

        private void DrawGlow(Graphics g, PointF center, float radius, Color color, int strength)
        {
            for (int i = 0; i < 4; i++)
            {
                float r = radius * (1f - i * 0.22f);
                int alpha = (int)(strength * (0.32f + i * 0.22f));
                using (var brush = new SolidBrush(Color.FromArgb(Math.Min(255, alpha), color)))
                {
                    g.FillEllipse(brush, center.X - r, center.Y - r * 0.72f, r * 2f, r * 1.45f);
                }
            }
        }

        private void PaintHeader(Graphics g, Layout l)
        {
            DrawText(g, "任务栏外观", _fTitle, l.Title, TextPrimary, ContentAlignment.MiddleLeft);
            DrawText(g, "让任务栏贴合你的桌面，所有改动立即生效", _fSub, l.Subtitle, TextSecondary, ContentAlignment.MiddleLeft);

            var center = new PointF(l.Close.X + l.Close.Width / 2f, l.Close.Y + l.Close.Height / 2f);
            if (_hover.Part == UiPart.Close)
            {
                using (var brush = new SolidBrush(Color.FromArgb(28, 255, 255, 255)))
                {
                    g.FillEllipse(brush, l.Close);
                }
            }

            Color color = _hover.Part == UiPart.Close ? TextPrimary : TextMuted;
            float d = S(5f);
            using (var pen = new Pen(color, S(1.6f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, center.X - d, center.Y - d, center.X + d, center.Y + d);
                g.DrawLine(pen, center.X + d, center.Y - d, center.X - d, center.Y + d);
            }
        }

        private void PaintSectionHeader(Graphics g, RectangleF rect, string title, string right)
        {
            using (var brush = new SolidBrush(Accent))
            {
                using (var path = IconFactory.Rounded(new RectangleF(rect.X, rect.Y + S(4f), S(3f), S(11f)), S(1.5f)))
                {
                    g.FillPath(brush, path);
                }
            }

            DrawText(g, title, _fSection,
                new RectangleF(rect.X + S(10f), rect.Y, rect.Width, rect.Height),
                TextPrimary, ContentAlignment.MiddleLeft);

            if (!string.IsNullOrEmpty(right))
            {
                DrawText(g, right, _fSmall,
                    new RectangleF(rect.X + S(10f), rect.Y, rect.Width - S(10f), rect.Height),
                    TextMuted, ContentAlignment.MiddleRight);
            }
        }

        private void PaintLook(Graphics g, Layout l)
        {
            PaintSectionHeader(g, l.SectionLook, "外观模式", AppearanceInfo.Description(_context.Config.Base));

            for (int i = 0; i < AppearanceInfo.All.Length; i++)
            {
                Appearance appearance = AppearanceInfo.All[i];
                var rect = l.Tiles[i];

                bool selected = _context.Config.Base == appearance;
                bool hover = _hover.Part == UiPart.Tile && _hover.Index == i;
                bool pressed = _pressed.Part == UiPart.Tile && _pressed.Index == i;

                DrawCard(g, rect, selected, hover, pressed);
                DrawPreview(g, new RectangleF(rect.X + S(10f), rect.Y + S(9f), rect.Width - S(20f), S(40f)), appearance);

                if (selected)
                {
                    using (var brush = new SolidBrush(Accent))
                    {
                        g.FillEllipse(brush, rect.Right - S(16f), rect.Y + S(10f), S(7f), S(7f));
                    }
                }

                DrawText(g, AppearanceInfo.Name(appearance),
                    selected ? _fTileBold : _fTile,
                    new RectangleF(rect.X, rect.Y + S(57f), rect.Width, S(18f)),
                    selected ? TextPrimary : TextSecondary,
                    ContentAlignment.MiddleCenter);
            }
        }

        private void DrawCard(Graphics g, RectangleF rect, bool selected, bool hover, bool pressed)
        {
            using (var path = IconFactory.Rounded(rect, S(12f)))
            {
                Color fill;
                if (selected) fill = Color.FromArgb(30, Accent);
                else if (pressed) fill = Color.FromArgb(24, 255, 255, 255);
                else if (hover) fill = Color.FromArgb(16, 255, 255, 255);
                else fill = Color.FromArgb(9, 255, 255, 255);

                using (var brush = new SolidBrush(fill))
                {
                    g.FillPath(brush, path);
                }

                Color border;
                if (selected) border = Color.FromArgb(200, Accent);
                else border = Color.FromArgb(hover ? 28 : 18, 255, 255, 255);

                using (var pen = new Pen(border, selected ? S(1.6f) : S(1f)))
                {
                    g.DrawPath(pen, path);
                }
            }
        }

        private void DrawPreview(Graphics g, RectangleF area, Appearance appearance)
        {
            Color tint = _context.Config.TintColor;
            int alpha = (int)Math.Round(_context.Config.EffectiveOpacity * 2.55);

            using (var clip = IconFactory.Rounded(area, S(6f)))
            {
                GraphicsState state = g.Save();
                g.SetClip(clip, CombineMode.Replace);

                g.DrawImage(_wallpaper, area);

                float barHeight = S(13f);
                var bar = new RectangleF(area.X, area.Bottom - barHeight, area.Width, barHeight);

                switch (appearance)
                {
                    case Appearance.Normal:
                        using (var brush = new SolidBrush(Color.FromArgb(235, 0x1E, 0x1F, 0x24)))
                        {
                            g.FillRectangle(brush, bar);
                        }
                        break;

                    case Appearance.Opaque:
                        using (var brush = new SolidBrush(tint))
                        {
                            g.FillRectangle(brush, bar);
                        }
                        break;

                    case Appearance.Clear:
                        // 透明：完全透出背后的内容，不加色调
                        break;

                    case Appearance.Blur:
                        // 模糊：只做背景虚化，不带色调
                        g.DrawImage(_wallpaperBlur, bar);
                        break;

                    default:
                        g.DrawImage(_wallpaperBlur, bar);
                        using (var brush = new SolidBrush(Color.FromArgb(Math.Max(90, alpha), tint)))
                        {
                            g.FillRectangle(brush, bar);
                        }
                        break;
                }

                using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255), S(1f)))
                {
                    g.DrawLine(pen, bar.Left, bar.Top + S(0.5f), bar.Right, bar.Top + S(0.5f));
                }

                float iconHeight = barHeight * 0.42f;
                float iconY = bar.Top + (barHeight - iconHeight) / 2f;
                using (var brush = new SolidBrush(Color.FromArgb(215, 255, 255, 255)))
                {
                    g.FillRectangle(brush, area.X + S(7f), iconY, iconHeight * 1.1f, iconHeight);
                    for (int i = 0; i < 3; i++)
                    {
                        g.FillRectangle(brush, area.X + S(27f) + i * S(11f), iconY, iconHeight * 0.9f, iconHeight);
                    }
                }

                g.Restore(state);

                using (var pen = new Pen(Color.FromArgb(30, 255, 255, 255), S(1f)))
                {
                    g.DrawPath(pen, clip);
                }
            }
        }

        private void PaintTint(Graphics g, Layout l)
        {
            bool opacityActive = _context.Config.Base == Appearance.Acrylic;
            PaintSectionHeader(g, l.SectionTint, "任务栏颜色",
                "不透明度 " + _context.Config.EffectiveOpacity + "%" + (opacityActive ? string.Empty : " · 仅亚克力"));

            for (int i = 0; i < TintPresets.Length; i++)
            {
                bool selected = SameColor(_context.Config.TintColor, TintPresets[i]);
                bool hover = _hover.Part == UiPart.Swatch && _hover.Index == i;
                DrawSwatch(g, l.Swatches[i], TintPresets[i], selected, hover);
            }

            DrawCustomTint(g, l.CustomTint);
            DrawSlider(g, l);
        }

        private void DrawSwatch(Graphics g, RectangleF rect, Color color, bool selected, bool hover)
        {
            if (selected)
            {
                using (var path = IconFactory.Rounded(Inflate(rect, S(4f)), S(10f)))
                using (var pen = new Pen(Color.FromArgb(220, Accent), S(1.4f)))
                {
                    g.DrawPath(pen, path);
                }
            }

            using (var path = IconFactory.Rounded(rect, S(8f)))
            {
                using (var brush = new SolidBrush(color))
                {
                    g.FillPath(brush, path);
                }

                using (var pen = new Pen(Color.FromArgb(hover ? 90 : 40, 255, 255, 255), S(1f)))
                {
                    g.DrawPath(pen, path);
                }
            }

            if (!selected) return;

            float luminance = (color.R * 0.299f + color.G * 0.587f + color.B * 0.114f) / 255f;
            Color mark = luminance > 0.65f ? Color.FromArgb(0x16, 0x1A, 0x20) : Color.White;
            float cx = rect.X + rect.Width / 2f;
            float cy = rect.Y + rect.Height / 2f;
            float d = S(3f);
            using (var pen = new Pen(mark, S(1.6f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - d * 1.9f, cy + d * 0.1f),
                    new PointF(cx - d * 0.4f, cy + d * 1.6f),
                    new PointF(cx + d * 2.0f, cy - d * 1.6f)
                });
            }
        }

        private void DrawCustomTint(Graphics g, RectangleF rect)
        {
            bool custom = true;
            for (int i = 0; i < TintPresets.Length; i++)
            {
                if (SameColor(_context.Config.TintColor, TintPresets[i]))
                {
                    custom = false;
                    break;
                }
            }

            bool hover = _hover.Part == UiPart.CustomTint;

            using (var path = IconFactory.Rounded(rect, S(8f)))
            {
                using (var brush = new SolidBrush(Color.FromArgb(hover ? 24 : 12, 255, 255, 255)))
                {
                    g.FillPath(brush, path);
                }

                using (var pen = new Pen(
                    custom ? Color.FromArgb(210, Accent) : Color.FromArgb(30, 255, 255, 255),
                    custom ? S(1.4f) : S(1f)))
                {
                    g.DrawPath(pen, path);
                }
            }

            float dotSize = S(10f);
            using (var brush = new SolidBrush(_context.Config.TintColor))
            {
                g.FillEllipse(brush, rect.X + S(9f), rect.Y + (rect.Height - dotSize) / 2f, dotSize, dotSize);
            }

            DrawText(g, "自定义…", _fSmall,
                new RectangleF(rect.X + S(24f), rect.Y, rect.Width - S(28f), rect.Height),
                hover ? TextPrimary : TextSecondary, ContentAlignment.MiddleLeft);
        }

        private void DrawSlider(Graphics g, Layout l)
        {
            bool active = _context.Config.Base == Appearance.Acrylic;
            float centerY = l.Slider.Y + l.Slider.Height / 2f;
            float x0 = l.Slider.X + S(9f);
            float x1 = l.Slider.Right - S(9f);
            float t = _context.Config.EffectiveOpacity / 100f;
            float x = x0 + (x1 - x0) * t;

            using (var pen = new Pen(Color.FromArgb(active ? 46 : 22, 255, 255, 255), S(4f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, x0, centerY, x1, centerY);
            }

            if (x - x0 > 0.5f)
            {
                Color from = active ? Accent : Color.FromArgb(70, 130, 140, 155);
                Color to = active ? Accent2 : Color.FromArgb(70, 110, 120, 135);
                using (var brush = new LinearGradientBrush(
                    new RectangleF(x0, centerY - S(3f), Math.Max(1f, x - x0), S(6f)),
                    from, to, 0f))
                using (var pen = new Pen(brush, S(4f)))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, x0, centerY, x, centerY);
                }
            }

            using (var brush = new SolidBrush(Color.FromArgb(45, 0, 0, 0)))
            {
                g.FillEllipse(brush, x - S(9f), centerY - S(8f) + S(1f), S(18f), S(18f));
            }

            using (var brush = new SolidBrush(active ? Color.White : Color.FromArgb(190, 214, 219, 228)))
            {
                g.FillEllipse(brush, x - S(8f), centerY - S(8f), S(16f), S(16f));
            }

            using (var brush = new SolidBrush(active ? Accent : Color.FromArgb(150, 140, 150, 168)))
            {
                g.FillEllipse(brush, x - S(3.5f), centerY - S(3.5f), S(7f), S(7f));
            }
        }

        private void PaintDynamic(Graphics g, Layout l)
        {
            PaintSectionHeader(g, l.SectionDyn, "动态外观", null);

            bool maxOn = _context.Config.MaximizedEnabled;
            DrawText(g, "窗口最大化时切换", _fRow,
                new RectangleF(l.MaxLabel.X, l.MaxLabel.Y, l.MaxLabel.Width - S(6f), l.MaxLabel.Height),
                maxOn ? TextPrimary : TextSecondary, ContentAlignment.MiddleLeft);
            DrawToggle(g, l.ToggleMax, maxOn, _hover.Part == UiPart.ToggleMax, _pressed.Part == UiPart.ToggleMax);
            DrawChips(g, l.MaxChips, _context.Config.Maximized, maxOn, UiPart.MaxChip);

            bool startOn = _context.Config.StartEnabled;
            DrawText(g, "开始菜单打开时切换", _fRow,
                new RectangleF(l.StartLabel.X, l.StartLabel.Y, l.StartLabel.Width - S(6f), l.StartLabel.Height),
                startOn ? TextPrimary : TextSecondary, ContentAlignment.MiddleLeft);
            DrawToggle(g, l.ToggleStart, startOn, _hover.Part == UiPart.ToggleStart, _pressed.Part == UiPart.ToggleStart);
            DrawChips(g, l.StartChips, _context.Config.Start, startOn, UiPart.StartChip);

            bool autoStart = _context.Config.AutoStart;
            DrawText(g, "开机自动启动", _fRow,
                new RectangleF(l.StartupLabel.X, l.StartupLabel.Y, l.StartupLabel.Width - S(6f), l.StartupLabel.Height),
                autoStart ? TextPrimary : TextSecondary, ContentAlignment.MiddleLeft);
            DrawToggle(g, l.ToggleStartup, autoStart, _hover.Part == UiPart.ToggleStartup, _pressed.Part == UiPart.ToggleStartup);
        }

        private void DrawChips(Graphics g, RectangleF[] chips, Appearance current, bool enabled, UiPart part)
        {
            for (int i = 0; i < chips.Length; i++)
            {
                Appearance appearance = AppearanceInfo.All[i];
                bool selected = appearance == current;
                bool hover = enabled && _hover.Part == part && _hover.Index == i;
                DrawChip(g, chips[i], AppearanceInfo.Name(appearance), selected, enabled, hover);
            }
        }

        private void DrawChip(Graphics g, RectangleF rect, string text, bool selected, bool enabled, bool hover)
        {
            using (var path = IconFactory.Rounded(rect, rect.Height / 2f))
            {
                Color fill;
                if (selected)
                {
                    fill = enabled ? Accent : Color.FromArgb(72, Accent);
                }
                else
                {
                    fill = Color.FromArgb(!enabled ? 5 : hover ? 15 : 8, 255, 255, 255);
                }

                using (var brush = new SolidBrush(fill))
                {
                    g.FillPath(brush, path);
                }

                if (!selected)
                {
                    using (var pen = new Pen(Color.FromArgb(enabled ? 18 : 10, 255, 255, 255), S(1f)))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            Color color;
            if (selected) color = enabled ? Color.White : Color.FromArgb(150, 255, 255, 255);
            else color = enabled ? TextSecondary : Color.FromArgb(90, TextMuted);

            DrawText(g, text, _fChip, rect, color, ContentAlignment.MiddleCenter);
        }

        private void DrawToggle(Graphics g, RectangleF rect, bool on, bool hover, bool pressed)
        {
            using (var path = IconFactory.Rounded(rect, rect.Height / 2f))
            {
                Color fill;
                if (on) fill = pressed ? Darken(Accent, 18) : hover ? Lighten(Accent, 20) : Accent;
                else fill = Color.FromArgb(hover ? 62 : 42, 255, 255, 255);

                using (var brush = new SolidBrush(fill))
                {
                    g.FillPath(brush, path);
                }
            }

            float pad = S(3f);
            float diameter = rect.Height - pad * 2f;
            float x = on ? rect.Right - pad - diameter : rect.X + pad;

            using (var brush = new SolidBrush(on ? Color.White : Color.FromArgb(0xC8, 0xD0, 0xDA)))
            {
                g.FillEllipse(brush, x, rect.Y + pad, diameter, diameter);
            }
        }

        private void PaintFooter(Graphics g, Layout l)
        {
            using (var pen = new Pen(Color.FromArgb(18, 255, 255, 255), S(1f)))
            {
                g.DrawLine(pen, l.Separator.X, l.Separator.Y, l.Separator.Right, l.Separator.Y);
            }

            float dot = S(8f);
            using (var brush = new SolidBrush(_context.Config.TintColor))
            {
                g.FillEllipse(brush, l.Status.X, l.Status.Y + S(4f), dot, dot);
            }

            using (var pen = new Pen(Color.FromArgb(50, 255, 255, 255), S(1f)))
            {
                g.DrawEllipse(pen, l.Status.X, l.Status.Y + S(4f), dot, dot);
            }

            DrawText(g, _context.StatusText, _fStatus,
                new RectangleF(l.Status.X + S(14f), l.Status.Y, l.Status.Width - S(14f), l.Status.Height),
                TextSecondary, ContentAlignment.MiddleLeft);

            string hint = _context.IsAutoHide
                ? "任务栏当前为自动隐藏：把鼠标移到屏幕底部即可看到效果"
                : "关闭这个窗口后会继续在托盘运行，右键托盘图标可随时切换";

            DrawText(g, hint, _fHint, l.Hint, TextMuted, ContentAlignment.TopLeft);

            DrawButton(g, l.Reset, "恢复默认设置", false,
                _hover.Part == UiPart.Reset, _pressed.Part == UiPart.Reset);
            DrawButton(g, l.Done, "完成", true,
                _hover.Part == UiPart.Done, _pressed.Part == UiPart.Done);
        }

        private void DrawButton(Graphics g, RectangleF rect, string text, bool primary, bool hover, bool pressed)
        {
            using (var path = IconFactory.Rounded(rect, S(10f)))
            {
                if (primary)
                {
                    Color top = pressed ? Darken(Accent, 14) : hover ? Lighten(Accent, 22) : Accent;
                    using (var brush = new LinearGradientBrush(rect, top, Darken(top, 26), 90f))
                    {
                        g.FillPath(brush, path);
                    }

                    using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255), S(1f)))
                    {
                        g.DrawPath(pen, path);
                    }
                }
                else
                {
                    using (var brush = new SolidBrush(Color.FromArgb(hover ? 16 : 8, 255, 255, 255)))
                    {
                        g.FillPath(brush, path);
                    }

                    using (var pen = new Pen(Color.FromArgb(hover ? 32 : 20, 255, 255, 255), S(1f)))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            DrawText(g, text, _fButton, rect, primary ? Color.White : TextSecondary, ContentAlignment.MiddleCenter);
        }

        // ---------------- 工具 ----------------

        private void DrawText(Graphics g, string text, Font font, RectangleF rect, Color color, ContentAlignment align)
        {
            if (string.IsNullOrEmpty(text) || font == null) return;

            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

            switch (align)
            {
                case ContentAlignment.TopCenter:
                case ContentAlignment.MiddleCenter:
                case ContentAlignment.BottomCenter:
                    flags |= TextFormatFlags.HorizontalCenter;
                    break;
                case ContentAlignment.TopRight:
                case ContentAlignment.MiddleRight:
                case ContentAlignment.BottomRight:
                    flags |= TextFormatFlags.Right;
                    break;
            }

            if (align == ContentAlignment.MiddleLeft
                || align == ContentAlignment.MiddleCenter
                || align == ContentAlignment.MiddleRight)
            {
                flags |= TextFormatFlags.VerticalCenter;
            }

            var bounds = new Rectangle(
                (int)Math.Round(rect.X),
                (int)Math.Round(rect.Y),
                Math.Max(1, (int)Math.Round(rect.Width)),
                Math.Max(1, (int)Math.Round(rect.Height)));

            TextRenderer.DrawText(g, text, font, bounds, color, flags);
        }

        private static RectangleF Inflate(RectangleF rect, float amount)
        {
            return new RectangleF(rect.X - amount, rect.Y - amount, rect.Width + amount * 2f, rect.Height + amount * 2f);
        }

        private static bool SameColor(Color a, Color b)
        {
            return a.R == b.R && a.G == b.G && a.B == b.B;
        }

        private static Color Darken(Color color, int amount)
        {
            return Color.FromArgb(
                color.A,
                Math.Max(0, color.R - amount),
                Math.Max(0, color.G - amount),
                Math.Max(0, color.B - amount));
        }

        private static Color Lighten(Color color, int amount)
        {
            return Color.FromArgb(
                color.A,
                Math.Min(255, color.R + amount),
                Math.Min(255, color.G + amount),
                Math.Min(255, color.B + amount));
        }

        // ---------------- 交互 ----------------

        private Hit HitTest(PointF point)
        {
            Layout l = _layout;
            if (l == null) return Hit.Empty;

            if (l.Close.Contains(point)) return new Hit(UiPart.Close, -1, l.Close);

            for (int i = 0; i < l.Tiles.Length; i++)
            {
                if (l.Tiles[i].Contains(point)) return new Hit(UiPart.Tile, i, l.Tiles[i]);
            }

            for (int i = 0; i < l.Swatches.Length; i++)
            {
                if (l.Swatches[i].Contains(point)) return new Hit(UiPart.Swatch, i, l.Swatches[i]);
            }

            if (l.CustomTint.Contains(point)) return new Hit(UiPart.CustomTint, -1, l.CustomTint);

            if (Inflate(l.Slider, S(8f)).Contains(point)) return new Hit(UiPart.Slider, -1, l.Slider);

            if (l.ToggleMax.Contains(point)) return new Hit(UiPart.ToggleMax, -1, l.ToggleMax);
            for (int i = 0; i < l.MaxChips.Length; i++)
            {
                if (l.MaxChips[i].Contains(point)) return new Hit(UiPart.MaxChip, i, l.MaxChips[i]);
            }

            if (l.ToggleStart.Contains(point)) return new Hit(UiPart.ToggleStart, -1, l.ToggleStart);
            for (int i = 0; i < l.StartChips.Length; i++)
            {
                if (l.StartChips[i].Contains(point)) return new Hit(UiPart.StartChip, i, l.StartChips[i]);
            }

            if (l.ToggleStartup.Contains(point)) return new Hit(UiPart.ToggleStartup, -1, l.ToggleStartup);

            if (l.Reset.Contains(point)) return new Hit(UiPart.Reset, -1, l.Reset);
            if (l.Done.Contains(point)) return new Hit(UiPart.Done, -1, l.Done);

            if (point.Y < S(86f)) return new Hit(UiPart.DragWindow, -1, RectangleF.Empty);

            return Hit.Empty;
        }

        private static bool IsInteractive(UiPart part)
        {
            return part != UiPart.None && part != UiPart.DragWindow;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (_sliderDrag)
            {
                UpdateSliderFromX(e.X);
                return;
            }

            Hit hit = HitTest(e.Location);
            if (!hit.Same(_hover))
            {
                _hover = hit;
                Cursor = IsInteractive(hit.Part) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);

            if (_sliderDrag) return;

            if (_hover.Part != UiPart.None)
            {
                _hover = Hit.Empty;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (e.Button != MouseButtons.Left) return;

            Hit hit = HitTest(e.Location);
            if (hit.Part == UiPart.DragWindow)
            {
                _form.StartDrag();
                return;
            }

            _pressed = hit;

            if (hit.Part == UiPart.Slider)
            {
                _sliderDrag = true;
                Capture = true;
                UpdateSliderFromX(e.X);
            }

            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            if (e.Button != MouseButtons.Left) return;

            if (_sliderDrag)
            {
                _sliderDrag = false;
                Capture = false;
                _context.SetOpacity(_context.Config.Opacity, true);
                Invalidate();
                return;
            }

            Hit pressed = _pressed;
            _pressed = Hit.Empty;

            Hit hit = HitTest(e.Location);
            if (pressed.Part != UiPart.None && pressed.Same(hit))
            {
                Execute(hit);
            }

            Invalidate();
        }

        private void UpdateSliderFromX(int x)
        {
            Layout l = _layout;
            if (l == null) return;

            float left = l.Slider.X + S(9f);
            float right = l.Slider.Right - S(9f);
            float t = (x - left) / Math.Max(1f, right - left);
            int value = (int)Math.Round(Math.Max(0f, Math.Min(1f, t)) * 100f);

            _context.SetOpacity(value, false);
            Invalidate();
        }

        private void Execute(Hit hit)
        {
            switch (hit.Part)
            {
                case UiPart.Close:
                case UiPart.Done:
                    _form.Hide();
                    return;

                case UiPart.Tile:
                    _context.SetBase(AppearanceInfo.All[hit.Index], true);
                    break;

                case UiPart.Swatch:
                    _context.SetTint(TintPresets[hit.Index], true);
                    break;

                case UiPart.CustomTint:
                    PickCustomTint();
                    break;

                case UiPart.ToggleMax:
                    _context.SetMaximizedEnabled(!_context.Config.MaximizedEnabled);
                    break;

                case UiPart.MaxChip:
                    _context.SetMaximizedMode(AppearanceInfo.All[hit.Index]);
                    break;

                case UiPart.ToggleStart:
                    _context.SetStartEnabled(!_context.Config.StartEnabled);
                    break;

                case UiPart.StartChip:
                    _context.SetStartMode(AppearanceInfo.All[hit.Index]);
                    break;

                case UiPart.ToggleStartup:
                    _context.ToggleAutoStart();
                    break;

                case UiPart.Reset:
                    _context.ResetDefaults();
                    break;
            }

            Invalidate();
        }

        private void PickCustomTint()
        {
            using (var dialog = new ColorDialog
            {
                FullOpen = true,
                AnyColor = true,
                Color = _context.Config.TintColor
            })
            {
                if (dialog.ShowDialog(_form) == DialogResult.OK)
                {
                    _context.SetTint(dialog.Color, true);
                }
            }
        }
    }
}
