using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using SlvtToolHub.Services;

namespace SlvtToolHub
{
    public partial class App : Application
    {
        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            if (e.Args != null && e.Args.Any(a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)))
            {
                AttachConsole(-1);
                int code = RunSelfTest();
                Shutdown(code);
                return;
            }

            var win = new MainWindow();
            win.Show();
        }

        private int RunSelfTest()
        {
            try
            {
                var catSvc = new CatalogService();
                var cfg = catSvc.LoadSettings();
                var res = catSvc.LoadCatalogAsync(cfg, preferRemote: false).GetAwaiter().GetResult();

                var tweakSvc = new SystemTweaksService();
                var states = tweakSvc.QueryAllStates();

                var instSvc = new InstallerService();
                bool hasWinget = instSvc.IsWingetAvailable();

                string report =
                    "SLVTOS TOOLHUB SELF-TEST OK\r\n" +
                    "  Version        : v" + UpdateService.CurrentVersion + "\r\n" +
                    "  Exe dir        : " + CatalogService.GetExeDir() + "\r\n" +
                    "  Catalog source : " + res.Source + "\r\n" +
                    "  Catalog name   : " + res.Catalog.catalogName + "\r\n" +
                    "  Apps count     : " + (res.Catalog.apps != null ? res.Catalog.apps.Length : 0) + "\r\n" +
                    "  Categories     : " + string.Join(", ", (res.Catalog.apps ?? new Models.AppEntry[0]).Select(a => a.category).Distinct().OrderBy(x => x)) + "\r\n" +
                    "  Winget present : " + hasWinget + "\r\n" +
                    "  Admin context  : " + tweakSvc.IsAdmin() + "\r\n" +
                    "  Tweaks probed  : " + states.Count + "\r\n";

                Console.WriteLine(report);
                string logPath = Path.Combine(CatalogService.GetExeDir(), "self-test.log");
                File.WriteAllText(logPath, report);

                if (res.Catalog.apps == null || res.Catalog.apps.Length == 0)
                    return 2;
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("SELF-TEST FAIL: " + ex);
                return 1;
            }
        }
    }
}
