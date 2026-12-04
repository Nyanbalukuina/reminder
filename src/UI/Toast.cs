using System;
using System.Drawing;
using System.Windows.Forms;

namespace Reminder.UI
{
    internal sealed class Toast : Form
    {
        private static readonly AppPalette Palette = AppPalette.Business;

        public Toast(string message, string detail, string closeLabel, Action open)
        {
            AutoScaleMode   = AutoScaleMode.Dpi;
            Font            = new Font("Yu Gothic UI", 10.5f);
            ClientSize      = new Size(378, 138);
            BackColor       = Palette.Surface;
            ForeColor       = Palette.Text;
            ShowInTaskbar   = false;
            TopMost         = true;
            StartPosition   = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            Paint += delegate(object sender, PaintEventArgs e) {
                ControlPaint.DrawBorder(e.Graphics, ClientRectangle, Palette.Border, ButtonBorderStyle.Solid);
            };
            var dismiss = new Button { Text = "×", AccessibleName = closeLabel, Location = new Point(333, 9), Size = new Size(36, 29), FlatStyle = FlatStyle.Flat, ForeColor = ForeColor, BackColor = Color.Transparent };
            dismiss.FlatAppearance.BorderSize = 0;
            dismiss.Click += delegate { Close(); };
            Controls.Add(dismiss);
            var caption = new Label { Text = App.DisplayName, Location = new Point(17, 13), Size = new Size(304, 21), ForeColor = Palette.Muted, BackColor = Color.Transparent };
            var text = new Label { Text = message, Location = new Point(17, 41), Size = new Size(343, 58), Font = new Font(Font.FontFamily, 13, FontStyle.Bold), AutoEllipsis = true, Cursor = Cursors.Hand, BackColor = Color.Transparent };
            var at = new Label { Text = detail, Location = new Point(17, 106), Size = new Size(343, 23), ForeColor = Palette.Muted, BackColor = Color.Transparent };
            text.Click += delegate { open(); };
            Controls.AddRange(new Control[] { caption, text, at });
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void OnLoad(EventArgs e)
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - 14, area.Bottom - Height - 14);
            base.OnLoad(e);
        }
    }
}
