using System.Drawing;

namespace MeetingReminder.UI
{
    internal sealed class AppPalette
    {
        public static readonly AppPalette Business = new AppPalette(
            0xEAEFF3, 0xF6F8FA, 0xFFFFFF, 0x202B36, 0x4C5C69, 0x31475C, 0xFFFFFF, 0xA3AFBA, 0xDDE5EC);

        public readonly Color Window, Surface, Field, Text, Muted, Accent, OnAccent, Border, Header;

        private AppPalette(int window, int surface, int field, int text, int muted, int accent, int onAccent, int border, int header)
        {
            Window   = Rgb(window);
            Surface  = Rgb(surface);
            Field    = Rgb(field);
            Text     = Rgb(text);
            Muted    = Rgb(muted);
            Accent   = Rgb(accent);
            OnAccent = Rgb(onAccent);
            Border   = Rgb(border);
            Header   = Rgb(header);
        }

        private static Color Rgb(int rgb)
        {
            return Color.FromArgb(unchecked((int)0xFF000000) | rgb);
        }
    }
}
