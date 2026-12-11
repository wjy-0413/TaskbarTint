using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace TaskbarTint
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Native.EnableDpiAwareness();

            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--export-icon", StringComparison.OrdinalIgnoreCase))
                {
                    IconFactory.SaveIco(args[i + 1]);
                    return;
                }
            }

            var options = CommandLine.Parse(args);

            if (options.Reset)
            {
                bool running;
                using (var probe = new Mutex(true, @"Local\TaskbarTint.SingleInstance", out running))
                {
                    if (!running)
                    {
                        Ipc.Send("reset");
                        return;
                    }
                }

                foreach (IntPtr bar in Native.GetTaskbars()) Native.ResetTaskbar(bar);
                Log.Info("已恢复系统默认外观（命令行 --reset）");
                return;
            }

            bool created;
            using (var mutex = new Mutex(true, @"Local\TaskbarTint.SingleInstance", out created))
            {
                if (!created)
                {
                    if (options.Set.HasValue)
                    {
                        Ipc.Send("set " + options.Set.Value);
                    }
                    else if (!options.Background)
                    {
                        Ipc.Send("show");
                    }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log.Error("界面线程异常", e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Error("未处理异常", e.ExceptionObject as Exception);

                try
                {
                    using (var context = new TaskbarTintContext(options))
                    {
                        Application.Run(context);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("启动失败", ex);
                    MessageBox.Show(
                        "TaskbarTint 启动失败：" + ex.Message + Environment.NewLine + Environment.NewLine +
                        "日志：" + AppConfig.Directory,
                        "TaskbarTint",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
        }
    }

    internal sealed class CommandLine
    {
        public bool Background { get; private set; }
        public bool Reset { get; private set; }
        public Appearance? Set { get; private set; }

        public static CommandLine Parse(string[] args)
        {
            var options = new CommandLine();
            if (args == null) return options;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = (args[i] ?? string.Empty).Trim();
                if (arg.Length == 0) continue;

                if (string.Equals(arg, "--background", StringComparison.OrdinalIgnoreCase)) options.Background = true;
                else if (string.Equals(arg, "--reset", StringComparison.OrdinalIgnoreCase)) options.Reset = true;
                else if (string.Equals(arg, "--show", StringComparison.OrdinalIgnoreCase)) options.Background = false;
                else if (arg.StartsWith("--set", StringComparison.OrdinalIgnoreCase))
                {
                    string value = null;
                    int eq = arg.IndexOf('=');
                    if (eq > 0) value = arg.Substring(eq + 1);
                    else if (i + 1 < args.Length) value = args[++i];

                    Appearance appearance;
                    if (!string.IsNullOrWhiteSpace(value) && AppearanceInfo.TryParse(value, out appearance))
                    {
                        options.Set = appearance;
                    }
                }
            }

            return options;
        }
    }

    /// <summary>第二实例唤起第一实例（托盘/命令行）。</summary>
    internal static class SingleInstance
    {
        private const string EventName = @"Local\TaskbarTint.Show";
        private static EventWaitHandle _handle;
        private static RegisteredWaitHandle _registration;

        public static bool Signal()
        {
            try
            {
                using (EventWaitHandle handle = EventWaitHandle.OpenExisting(EventName))
                {
                    handle.Set();
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void Listen(Action callback)
        {
            _handle = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            _registration = ThreadPool.RegisterWaitForSingleObject(
                _handle,
                (state, timedOut) =>
                {
                    if (timedOut) return;
                    try { callback(); }
                    catch (Exception ex) { Log.Error("处理实例消息失败", ex); }
                },
                null,
                Timeout.Infinite,
                false);
        }

        public static void Stop()
        {
            if (_registration != null)
            {
                try { _registration.Unregister(null); } catch (Exception) { }
                _registration = null;
            }

            if (_handle != null)
            {
                try { _handle.Close(); } catch (Exception) { }
                _handle = null;
            }
        }
    }

    /// <summary>跨进程的极简命令通道：写命令文件 + 设事件。</summary>
    internal static class Ipc
    {
        public static string CommandPath
        {
            get { return System.IO.Path.Combine(AppConfig.Directory, "command.txt"); }
        }

        public static void Send(string command)
        {
            try
            {
                System.IO.Directory.CreateDirectory(AppConfig.Directory);
                System.IO.File.WriteAllText(CommandPath, command);
            }
            catch (Exception ex)
            {
                Log.Warn("写入命令失败：" + ex.Message);
                return;
            }

            SingleInstance.Signal();
        }

        public static string ReadAndClear()
        {
            try
            {
                if (!System.IO.File.Exists(CommandPath)) return null;
                string text = System.IO.File.ReadAllText(CommandPath).Trim();
                System.IO.File.Delete(CommandPath);
                return text;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
