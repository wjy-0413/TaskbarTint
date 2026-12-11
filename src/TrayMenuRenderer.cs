using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TaskbarTint
{
    /// <summary>托盘右键菜单的深色配色表。</summary>
    internal sealed class DarkColorTable : ProfessionalColorTable
    {
        private static readonly Color Background = Color.FromArgb(0x17, 0x18, 0x1D);
        private static readonly Color Border = Color.FromArgb(0x2A, 0x2C, 0x34);
        private static readonly Color Selected = Color.FromArgb(0x23, 0x25, 0x2C);
        private static readonly Color Pressed = Color.FromArgb(0x2B, 0x2D, 0x36);

        public override Color ToolStripDropDownBackground { get { return Background; } }
        public override Color ImageMarginGradientBegin { get { return Background; } }
        public override Color ImageMarginGradientMiddle { get { return Background; } }
        public override Color ImageMarginGradientEnd { get { return Background; } }
        public override Color MenuBorder { get { return Border; } }
        public override Color MenuItemBorder { get { return Selected; } }
        public override Color MenuItemSelected { get { return Selected; } }
        public override Color MenuItemSelectedGradientBegin { get { return Selected; } }
        public override Color MenuItemSelectedGradientEnd { get { return Selected; } }
        public override Color MenuItemPressedGradientBegin { get { return Pressed; } }
        public override Color MenuItemPressedGradientMiddle { get { return Pressed; } }
        public override Color MenuItemPressedGradientEnd { get { return Pressed; } }
        public override Color SeparatorDark { get { return Color.FromArgb(0x27, 0x29, 0x31); } }
        public override Color SeparatorLight { get { return Color.FromArgb(0x27, 0x29, 0x31); } }
        public override Color CheckBackground { get { return Selected; } }
        public override Color CheckSelectedBackground { get { return Selected; } }
        public override Color CheckPressedBackground { get { return Selected; } }
    }

    /// <summary>深色菜单渲染：圆角悬停块、蓝色选中点、细分隔线。</summary>
    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        private static readonly Color TextNormal = Color.FromArgb(0xE4, 0xE7, 0xEC);
        private static readonly Color TextMuted = Color.FromArgb(0x6E, 0x75, 0x80);
        private static readonly Color CheckDot = Color.FromArgb(0x4C, 0x8D, 0xFF);

        public DarkMenuRenderer()
            : base(new DarkColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var brush = new SolidBrush(Color.FromArgb(0x17, 0x18, 0x1D)))
            {
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(Color.FromArgb(0x2A, 0x2C, 0x34)))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (var brush = new SolidBrush(Color.FromArgb(0x17, 0x18, 0x1D)))
            {
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected && !e.Item.Pressed) return;

            var rect = new RectangleF(4, 0, e.Item.Width - 8, e.Item.Height - 1);
            using (var path = IconFactory.Rounded(rect, 5f))
            using (var brush = new SolidBrush(
                e.Item.Pressed
                    ? Color.FromArgb(0x2B, 0x2D, 0x36)
                    : Color.FromArgb(0x23, 0x25, 0x2C)))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(brush, path);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (!e.Item.Enabled)
            {
                e.TextColor = TextMuted;
            }
            else if (e.Item.Selected || e.Item.Pressed)
            {
                e.TextColor = Color.White;
            }
            else
            {
                e.TextColor = TextNormal;
            }

            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle area = e.ImageRectangle;
            float size = 9f;
            var dot = new RectangleF(
                area.X + (area.Width - size) / 2f,
                area.Y + (area.Height - size) / 2f,
                size,
                size);

            using (var brush = new SolidBrush(CheckDot))
            {
                g.FillEllipse(brush, dot);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var pen = new Pen(Color.FromArgb(0x27, 0x29, 0x31)))
            {
                e.Graphics.DrawLine(pen, 12, y, e.Item.Width - 12, y);
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Color.FromArgb(0x8B, 0x92, 0x9E);
            base.OnRenderArrow(e);
        }
    }
}
