using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace TaskbarTint
{
    /// <summary>持久化配置，存放在 %APPDATA%\TaskbarTint\config.json。</summary>
    internal sealed class AppConfig
    {
        public string Mode { get; set; }
        public string Tint { get; set; }
        public int Opacity { get; set; }
        public bool MaximizedEnabled { get; set; }
        public string MaximizedMode { get; set; }
        public bool StartEnabled { get; set; }
        public string StartMode { get; set; }
        public bool AutoStart { get; set; }

        public static string Directory
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TaskbarTint"); }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(Directory, "config.json"); }
        }

        public AppConfig()
        {
            Mode = "Acrylic";
            Tint = "#14141A";
            Opacity = 70;
            MaximizedEnabled = true;
            MaximizedMode = "Blur";
            StartEnabled = false;
            StartMode = "Blur";
            AutoStart = false;
        }

        [System.Web.Script.Serialization.ScriptIgnore]
        public Appearance Base
        {
            get { return AppearanceInfo.Parse(Mode); }
            set { Mode = value.ToString(); }
        }

        [System.Web.Script.Serialization.ScriptIgnore]
        public Appearance Maximized
        {
            get { return AppearanceInfo.Parse(MaximizedMode); }
            set { MaximizedMode = value.ToString(); }
        }

        [System.Web.Script.Serialization.ScriptIgnore]
        public Appearance Start
        {
            get { return AppearanceInfo.Parse(StartMode); }
            set { StartMode = value.ToString(); }
        }

        [System.Web.Script.Serialization.ScriptIgnore]
        public Color TintColor
        {
            get
            {
                Color color;
                return TryParseColor(Tint, out color) ? color : Color.FromArgb(0x14, 0x14, 0x1A);
            }
            set { Tint = ToHex(value); }
        }

        [System.Web.Script.Serialization.ScriptIgnore]
        public int EffectiveOpacity
        {
            get { return Math.Max(0, Math.Min(100, Opacity)); }
        }

        /// <summary>给 SetWindowCompositionAttribute 用的 ARGB 整数（低字节为 R）。</summary>
        public int Argb(Appearance appearance)
        {
            Color tint = TintColor;
            int alpha;

            switch (appearance)
            {
                case Appearance.Opaque:
                    alpha = 255;                       // 纯色填充
                    break;
                case Appearance.Acrylic:
                    alpha = (int)Math.Round(EffectiveOpacity * 255.0 / 100.0);
                    if (alpha < 1) alpha = 1;          // 亚克力 alpha=0 会被系统忽略
                    if (alpha > 255) alpha = 255;
                    break;
                default:
                    alpha = 0;                         // 正常 / 透明 / 模糊：不带色调
                    break;
            }

            return (alpha << 24) | (tint.B << 16) | (tint.G << 8) | tint.R;
        }

        public void Normalize()
        {
            Appearance a;
            if (!AppearanceInfo.TryParse(Mode, out a)) Mode = "Acrylic";
            else Mode = a.ToString();

            if (!AppearanceInfo.TryParse(MaximizedMode, out a)) MaximizedMode = "Blur";
            else MaximizedMode = a.ToString();

            if (!AppearanceInfo.TryParse(StartMode, out a)) StartMode = "Blur";
            else StartMode = a.ToString();

            if (Opacity < 0) Opacity = 0;
            if (Opacity > 100) Opacity = 100;

            Color color;
            if (!TryParseColor(Tint, out color)) Tint = "#14141A";
        }

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    var config = new JavaScriptSerializer().Deserialize<AppConfig>(json);
                    if (config != null)
                    {
                        config.Normalize();
                        config.AutoStart = AutoStartManager.IsEnabled();
                        return config;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("读取配置失败，使用默认值：" + ex.Message);
            }

            var fallback = new AppConfig();
            fallback.Normalize();
            fallback.AutoStart = AutoStartManager.IsEnabled();
            return fallback;
        }

        public void Save()
        {
            try
            {
                Normalize();
                System.IO.Directory.CreateDirectory(Directory);
                string json = new JavaScriptSerializer { MaxJsonLength = 65536 }.Serialize(this);
                File.WriteAllText(ConfigPath, json, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Log.Warn("保存配置失败：" + ex.Message);
            }
        }

        public static string ToHex(Color color)
        {
            return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
        }

        public static bool TryParseColor(string text, out Color color)
        {
            color = Color.Empty;
            if (string.IsNullOrWhiteSpace(text)) return false;

            string t = text.Trim();
            if (t.StartsWith("#", StringComparison.Ordinal)) t = t.Substring(1);
            if (t.Length == 3)
            {
                t = new string(new[] { t[0], t[0], t[1], t[1], t[2], t[2] });
            }
            if (t.Length != 6) return false;

            int value;
            if (!int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value)) return false;

            color = Color.FromArgb((value >> 16) & 0xFF, (value >> 8) & 0xFF, value & 0xFF);
            return true;
        }
    }

    /// <summary>开机自启：HKCU\...\Run。</summary>
    internal static class AutoStartManager
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "TaskbarTint";

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    return key != null && key.GetValue(ValueName) != null;
                }
            }
            catch (Exception) { }
            return false;
        }

        public static void Set(bool enabled)
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key == null) return;

                if (enabled)
                {
                    string exe = System.Reflection.Assembly.GetEntryAssembly().Location;
                    key.SetValue(ValueName, "\"" + exe + "\" --background");
                }
                else
                {
                    key.DeleteValue(ValueName, false);
                }
            }
        }
    }

    /// <summary>轻量日志，超过 256 KB 自动重来。</summary>
    internal static class Log
    {
        private static readonly object Sync = new object();

        private static string FilePath
        {
            get { return Path.Combine(AppConfig.Directory, "taskbar.log"); }
        }

        public static void Info(string message) { Write("INFO", message); }
        public static void Warn(string message) { Write("WARN", message); }

        public static void Error(string message, Exception ex)
        {
            Write("ERRO", message + (ex == null ? string.Empty : " -> " + ex));
        }

        private static void Write(string level, string message)
        {
            try
            {
                lock (Sync)
                {
                    System.IO.Directory.CreateDirectory(AppConfig.Directory);
                    var info = new FileInfo(FilePath);
                    if (info.Exists && info.Length > 256 * 1024)
                    {
                        try { File.Delete(FilePath); } catch (Exception) { }
                    }

                    string line = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}",
                        DateTime.Now,
                        level,
                        message);

                    File.AppendAllText(FilePath, line + Environment.NewLine, new UTF8Encoding(false));
                }
            }
            catch (Exception) { }
        }
    }
}
