using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TaskbarTint
{
    /// <summary>大圆角边框的光晕效果、自定义绘制的设置窗口。</summary>
    internal sealed class SettingsForm : Form
    {
        private readonly SettingsView _view;
        private bool _allowClose;

        public SettingsForm(TaskbarTintContext context)
        {
            SuspendLayout();

            Text = "任务栏外观";
            Icon = IconFactory.AppIcon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(0x0D, 0x0E, 0x12);
            Padding = new Padding(0);

            _view = new SettingsView(context, this) { Dock = DockStyle.Fill };
            Controls.Add(_view);

            ResumeLayout(false);
        }

        public void RefreshUi()
        {
            if (_view != null) _view.Invalidate();
        }

        public void AllowClose()
        {
            _allowClose = true;
        }

        public void StartDrag()
        {
            Native.ReleaseCapture();
            Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            float scale = Native.DpiOf(Handle) / 96f;
            ClientSize = new Size(
                (int)Math.Round(SettingsView.DesignWidth * scale),
                (int)Math.Round(SettingsView.DesignHeight * scale));

            // CenterScreen 在按 DPI 放大之前算过一次，会偏；这里按最终尺寸在工作区内重新居中
            Rectangle work = Screen.FromHandle(Handle).WorkingArea;
            int x = work.Left + Math.Max(0, (work.Width - Width) / 2);
            int y = work.Top + Math.Max(0, (work.Height - Height) / 2);
            Location = new Point(x, y);

            UpdateRegion();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0) return;

            try
            {
                float scale = Native.DpiOf(Handle) / 96f;
                using (GraphicsPath path = IconFactory.Rounded(new RectangleF(0, 0, Width, Height), 16f * scale))
                {
                    Region old = Region;
                    Region = new Region(path);
                    if (old != null) old.Dispose();
                }
            }
            catch (Exception) { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
                return;
            }

            base.OnFormClosing(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                Hide();
                e.Handled = true;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
        }
    }
}
