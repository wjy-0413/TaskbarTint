using System;

namespace TaskbarTint
{
    /// <summary>任务栏的五种外观。</summary>
    public enum Appearance
    {
        Normal = 0,
        Opaque = 1,
        Clear = 2,
        Blur = 3,
        Acrylic = 4
    }

    internal static class AppearanceInfo
    {
        public static readonly Appearance[] All =
        {
            Appearance.Normal,
            Appearance.Opaque,
            Appearance.Clear,
            Appearance.Blur,
            Appearance.Acrylic
        };

        public static string Name(Appearance a)
        {
            switch (a)
            {
                case Appearance.Opaque: return "不透明";
                case Appearance.Clear: return "透明";
                case Appearance.Blur: return "模糊";
                case Appearance.Acrylic: return "亚克力";
                default: return "正常";
            }
        }

        public static string Description(Appearance a)
        {
            switch (a)
            {
                case Appearance.Opaque: return "纯色填充，遮挡壁纸";
                case Appearance.Clear: return "完全透出壁纸与窗口";
                case Appearance.Blur: return "高斯模糊，磨砂玻璃";
                case Appearance.Acrylic: return "模糊 + 色调，毛玻璃";
                default: return "Windows 默认外观";
            }
        }

        public static int AccentState(Appearance a)
        {
            switch (a)
            {
                case Appearance.Opaque: return Native.ACCENT_GRADIENT;
                case Appearance.Clear: return Native.ACCENT_TRANSPARENT_GRADIENT;
                case Appearance.Blur: return Native.ACCENT_BLURBEHIND;
                case Appearance.Acrylic: return Native.ACCENT_ACRYLIC_BLURBEHIND;
                default: return Native.ACCENT_DISABLED;
            }
        }

        public static bool UsesTransparency(Appearance a)
        {
            return a == Appearance.Clear || a == Appearance.Blur || a == Appearance.Acrylic;
        }

        public static bool TryParse(string text, out Appearance value)
        {
            value = Appearance.Acrylic;
            if (string.IsNullOrWhiteSpace(text)) return false;

            string t = text.Trim();
            foreach (Appearance a in All)
            {
                if (string.Equals(a.ToString(), t, StringComparison.OrdinalIgnoreCase))
                {
                    value = a;
                    return true;
                }
            }

            switch (t)
            {
                case "正常": value = Appearance.Normal; return true;
                case "不透明": value = Appearance.Opaque; return true;
                case "透明": value = Appearance.Clear; return true;
                case "模糊": value = Appearance.Blur; return true;
                case "亚克力": value = Appearance.Acrylic; return true;
            }

            return false;
        }

        public static Appearance Parse(string text)
        {
            Appearance a;
            return TryParse(text, out a) ? a : Appearance.Acrylic;
        }
    }
}
