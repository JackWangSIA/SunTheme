using System;
using System.IO;
using System.Net;
using System.Windows.Forms;

namespace SunTheme
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol | SecurityProtocolType.Tls12;
            }
            catch
            {
                // .NET 4.8 enables modern TLS by default; this is only a safety net.
            }

            if (args.Length > 0 && string.Equals(args[0], "--selftest", StringComparison.Ordinal))
            {
                string report = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "SunTheme-selftest.txt");
                return SelfTest.Run(report);
            }
            if (args.Length > 0 && string.Equals(args[0], "--uishot", StringComparison.Ordinal))
            {
                string outDir = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "SunTheme-uishot");
                return UiTests.Run(outDir);
            }
            if (args.Length > 0 && string.Equals(args[0], "--ambient", StringComparison.Ordinal))
            {
                return AmbientHost.Run();
            }
            if (args.Length > 1 && string.Equals(args[0], "--ambient-store", StringComparison.Ordinal))
            {
                bool once = args.Length > 2 && string.Equals(args[2], "once", StringComparison.Ordinal);
                return AmbientHost.Run(new StateStore(args[1]), once);
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
                {
                    try
                    {
                        MessageBox.Show("SunTheme 遇到意外错误：\n\n" + e.Exception.Message, "SunTheme",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    catch { }
                };

                StateStore store = new StateStore();
                SunThemeScheduler scheduler = new SunThemeScheduler();
                ThemeService theme = new ThemeService(true);
                ScheduleInstaller installer = new ScheduleInstaller(store, scheduler, theme);
                MainForm form = new MainForm(installer);
                Application.Run(form);
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    MessageBox.Show("SunTheme 无法启动：\n\n" + ex.Message, "SunTheme",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
                return 1;
            }
        }
    }
}
