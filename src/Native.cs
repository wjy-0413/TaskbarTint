using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace TaskbarTint
{
    /// <summary>任务栏窗口枚举与「窗口合成属性」相关原生调用。</summary>
    internal static class Native
    {
        public const int WCA_ACCENT_POLICY = 19;

        public const int ACCENT_DISABLED = 0;
        public const int ACCENT_GRADIENT = 1;
        public const int ACCENT_TRANSPARENT_GRADIENT = 2;
        public const int ACCENT_BLURBEHIND = 3;
        public const int ACCENT_ACRYLIC_BLURBEHIND = 4;

        public const int WM_DWMCOMPOSITIONCHANGED = 0x031E;
        public const int WM_NCLBUTTONDOWN = 0x00A1;
        public const int HTCAPTION = 2;

        private const uint MONITOR_DEFAULTTONEAREST = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct ACCENTPOLICY
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINCOMPATTRDATA
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string windowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);

        [DllImport("user32.dll")]
        private static extern bool SetWindowCompositionAttribute(IntPtr hwnd, ref WINCOMPATTRDATA data);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("shcore.dll")]
        private static extern int SetProcessDpiAwareness(int value);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        /// <summary>尽早声明 Per-Monitor V2，避免任务栏按虚拟化坐标错位。</summary>
        public static void EnableDpiAwareness()
        {
            try
            {
                if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return;
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }

            try { SetProcessDpiAwareness(2); return; }
            catch (Exception) { }

            try { SetProcessDPIAware(); }
            catch (Exception) { }
        }

        /// <summary>主任务栏 + 所有副屏任务栏。</summary>
        public static IntPtr[] GetTaskbars()
        {
            var list = new List<IntPtr>(2);

            IntPtr primary = FindWindow("Shell_TrayWnd", null);
            if (primary != IntPtr.Zero) list.Add(primary);

            IntPtr current = IntPtr.Zero;
            while (true)
            {
                current = FindWindowEx(IntPtr.Zero, current, "Shell_SecondaryTrayWnd", null);
                if (current == IntPtr.Zero) break;
                list.Add(current);
            }

            return list.ToArray();
        }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        /// <summary>取窗口所在显示器的 DPI。WinForms 的 DeviceDpi 在本机被抓到返回 96，故直接问系统。</summary>
        public static int DpiOf(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero)
            {
                try
                {
                    uint dpi = GetDpiForWindow(hwnd);
                    if (dpi >= 48 && dpi <= 480) return (int)dpi;
                }
                catch (Exception) { }
            }

            try
            {
                using (Graphics g = Graphics.FromHwnd(hwnd))
                {
                    int dpi = (int)Math.Round(g.DpiX);
                    if (dpi >= 48 && dpi <= 480) return dpi;
                }
            }
            catch (Exception) { }

            return 96;
        }

        /// <summary>给单个任务栏窗口设置 accent 状态。color 为 ARGB（低字节 R）。</summary>
        public static bool SetAccent(IntPtr hwnd, int state, int color)
        {
            if (hwnd == IntPtr.Zero) return false;

            var policy = new ACCENTPOLICY
            {
                AccentState = state,
                AccentFlags = 0,
                GradientColor = color,
                AnimationId = 0
            };

            var data = new WINCOMPATTRDATA
            {
                Attribute = WCA_ACCENT_POLICY,
                SizeOfData = Marshal.SizeOf(typeof(ACCENTPOLICY))
            };

            IntPtr buffer = Marshal.AllocHGlobal(data.SizeOfData);
            try
            {
                Marshal.StructureToPtr(policy, buffer, false);
                data.Data = buffer;
                return SetWindowCompositionAttribute(hwnd, ref data);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        /// <summary>让指定任务栏重绘为系统原生外观（即「正常」模式）。</summary>
        public static void ResetTaskbar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            SendMessage(hwnd, WM_DWMCOMPOSITIONCHANGED, IntPtr.Zero, IntPtr.Zero);
        }

        public static IntPtr MonitorOf(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return IntPtr.Zero;
            return MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        }

        public static bool IsMaximized(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            if (!IsWindowVisible(hwnd)) return false;
            return IsZoomed(hwnd);
        }

        public static IntPtr ForegroundWindow()
        {
            return GetForegroundWindow();
        }

        public static string ClassNameOf(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return string.Empty;
            var sb = new StringBuilder(256);
            GetClassName(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        /// <summary>开始菜单 / 搜索面板是否处于前台。</summary>
        public static bool IsShellFlyoutOpen()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;

            uint pid;
            GetWindowThreadProcessId(fg, out pid);
            if (pid == 0) return false;

            string name = ProcessNameOf(pid);
            return string.Equals(name, "StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "SearchApp", StringComparison.OrdinalIgnoreCase);
        }

        private static readonly Dictionary<uint, string> ProcessNames = new Dictionary<uint, string>();
        private static readonly object ProcessNamesLock = new object();

        public static string ProcessNameOf(uint pid)
        {
            if (pid == 0) return string.Empty;

            lock (ProcessNamesLock)
            {
                string cached;
                if (ProcessNames.TryGetValue(pid, out cached)) return cached;
            }

            string name = string.Empty;
            try
            {
                using (var p = Process.GetProcessById((int)pid))
                {
                    name = p.ProcessName;
                }
            }
            catch (Exception) { }

            lock (ProcessNamesLock)
            {
                if (ProcessNames.Count > 256) ProcessNames.Clear();
                ProcessNames[pid] = name;
            }

            return name;
        }

        /// <summary>任务栏是否启用了「自动隐藏」（读 StuckRects3 的隐藏位）。</summary>
        public static bool IsTaskbarAutoHide()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3"))
                {
                    if (key == null) return false;
                    var value = key.GetValue("Settings") as byte[];
                    if (value != null && value.Length > 9) return (value[8] & 0x02) != 0;
                }
            }
            catch (Exception) { }
            return false;
        }

        public static void BringToFront(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try { ShowWindow(hwnd, 5); } catch (Exception) { }
            try { SetForegroundWindow(hwnd); } catch (Exception) { }
        }
    }
}
