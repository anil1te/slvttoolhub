using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SlvtToolHub.Models;
using SlvtToolHub.Services;

namespace SlvtToolHub
{
    public partial class MainWindow : Window
    {
        private readonly CatalogService _catalogSvc = new CatalogService();
        private readonly InstallerService _installerSvc = new InstallerService();
        private readonly SystemTweaksService _tweakSvc = new SystemTweaksService();
        private readonly UpdateService _updateSvc = new UpdateService();

        private HubSettings _settings;
        private List<AppEntry> _allApps = new List<AppEntry>();
        private string _activeCategory = "ALL";
        private bool _isBusy = false;

        public MainWindow()
        {
            InitializeComponent();
            _installerSvc.Log += msg => Dispatcher.Invoke(() => AppendLog(msg));

            TxtAdminBadge.Text = _tweakSvc.IsAdmin() ? "[ ADMIN ]" : "[ USER ]";
            TxtAdminBadge.Foreground = _tweakSvc.IsAdmin() ? Brushes.White : new SolidColorBrush(Color.FromRgb(138, 138, 138));

            TxtTitle.Text = "SLVTOS // TOOLHUB v" + UpdateService.CurrentVersion;
            _settings = _catalogSvc.LoadSettings();
            TxtCatalogUrl.Text = _settings.catalogUrl ?? "";
            TxtGithubRepo.Text = _settings.githubRepo ?? "";
            TxtLocalPath.Text = _settings.localCatalogPath ?? "";

            HighlightNav("software");
            HighlightCategoryChip("ALL");
            RefreshTweaks();
            Loaded += async (s, e) => await LoadCatalogAsync(true);
        }

        private void AppendLog(string text)
        {
            string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + text + Environment.NewLine;
            TxtLog.AppendText(line);
            TxtLog.ScrollToEnd();
        }

        private async Task LoadCatalogAsync(bool preferRemote)
        {
            AppendLog("Loading software catalog...");
            var res = await _catalogSvc.LoadCatalogAsync(_settings, preferRemote);
            _allApps = (res.Catalog.apps ?? new AppEntry[0]).ToList();
            TxtSubtitle.Text = "// " + res.Source;
            ApplyFilter();
            AppendLog("Loaded " + _allApps.Count + " apps from " + res.Source);
        }

        private void ApplyFilter()
        {
            string q = (TxtSearch.Text ?? "").Trim();
            IEnumerable<AppEntry> view = _allApps;

            if (string.Equals(_activeCategory, "ONESHOT", StringComparison.OrdinalIgnoreCase))
            {
                view = view.Where(a => string.Equals(a.type, "oneshot", StringComparison.OrdinalIgnoreCase));
            }
            else if (!string.Equals(_activeCategory, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                view = view.Where(a => string.Equals((a.category ?? "").Trim(), _activeCategory, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrEmpty(q))
            {
                view = view.Where(a =>
                    (a.name ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (a.category ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (a.description ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            ListApps.ItemsSource = view.ToList();
            UpdateInstallCount();
        }

        private void HighlightCategoryChip(string cat)
        {
            _activeCategory = cat;
            foreach (var child in PanelCategoryChips.Children)
            {
                var btn = child as Button;
                if (btn == null) continue;
                bool active = string.Equals(btn.Tag as string, cat, StringComparison.OrdinalIgnoreCase);
                btn.Background = active ? Brushes.White : new SolidColorBrush(Color.FromRgb(14, 14, 14));
                btn.Foreground = active ? new SolidColorBrush(Color.FromRgb(5, 5, 5)) : new SolidColorBrush(Color.FromRgb(190, 190, 190));
                btn.BorderBrush = active ? Brushes.White : new SolidColorBrush(Color.FromRgb(38, 38, 38));
            }
        }

        private void CatChip_Click(object sender, RoutedEventArgs e)
        {
            var b = sender as Button;
            if (b == null) return;
            HighlightCategoryChip(b.Tag as string ?? "ALL");
            ApplyFilter();
        }

        private void BtnEssentials_Click(object sender, RoutedEventArgs e)
        {
            var essentials = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "7zip", "everything", "vcredist", "vcredist86", "dotnet8", "directx", "notepadpp", "winterm"
            };
            int count = 0;
            foreach (var a in _allApps)
            {
                if (essentials.Contains(a.id ?? ""))
                {
                    a.IsSelected = true;
                    count++;
                }
            }
            UpdateInstallCount();
            AppendLog("[OK] Selected " + count + " essential packages.");
        }

        private void UpdateInstallCount()
        {
            int n = _allApps.Count(a => a.IsSelected);
            BtnInstallSelected.Content = "[ INSTALL SELECTED (" + n + ") ]";
        }

        private void RefreshTweaks()
        {
            ListTweaks.ItemsSource = _tweakSvc.QueryAllStates();
            string exe = _tweakSvc.FindSlvtBarExe();
            bool running = _tweakSvc.IsSlvtBarRunning();
            bool autostart = _tweakSvc.IsSlvtBarAutostart();
            TxtSlvtBarStatus.Text = "STATUS: " + (running ? "RUNNING" : "STOPPED")
                + "  |  AUTOSTART: " + (autostart ? "ON" : "OFF")
                + "  |  EXE: " + (string.IsNullOrEmpty(exe) ? "MISSING" : exe);
            BtnSlvtBarAutostart.Content = autostart ? "[ AUTOSTART: ON ]" : "[ AUTOSTART: OFF ]";
        }

        private void HighlightNav(string active)
        {
            Button[] btns = { NavSoftware, NavSystem, NavCleanup, NavConfig };
            foreach (var b in btns)
            {
                bool isAct = string.Equals(b.Tag as string, active, StringComparison.OrdinalIgnoreCase);
                b.Background = isAct ? new SolidColorBrush(Color.FromRgb(26, 26, 26)) : new SolidColorBrush(Color.FromRgb(14, 14, 14));
                b.BorderBrush = isAct ? Brushes.White : new SolidColorBrush(Color.FromRgb(38, 38, 38));
                b.Foreground = isAct ? Brushes.White : new SolidColorBrush(Color.FromRgb(150, 150, 150));
            }
            ViewSoftware.Visibility = active == "software" ? Visibility.Visible : Visibility.Collapsed;
            ViewSystem.Visibility   = active == "system"   ? Visibility.Visible : Visibility.Collapsed;
            ViewCleanup.Visibility  = active == "cleanup"  ? Visibility.Visible : Visibility.Collapsed;
            ViewConfig.Visibility   = active == "config"   ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            var b = sender as Button;
            if (b != null) HighlightNav(b.Tag as string);
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        }

        private void BtnMin_Click(object sender, RoutedEventArgs e) { WindowState = WindowState.Minimized; }
        private void BtnClose_Click(object sender, RoutedEventArgs e) { Close(); }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e) { ApplyFilter(); }
        private void AppCheck_Click(object sender, RoutedEventArgs e) { UpdateInstallCount(); }

        private async void BtnSync_Click(object sender, RoutedEventArgs e) { await LoadCatalogAsync(true); }

        private void BtnClearSel_Click(object sender, RoutedEventArgs e)
        {
            foreach (var a in _allApps) a.IsSelected = false;
            UpdateInstallCount();
        }

        private async void BtnInstall_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            var selected = _allApps.Where(a => a.IsSelected).ToList();
            if (selected.Count == 0)
            {
                AppendLog("[!] No applications selected.");
                return;
            }

            // Auto-prepend WebView2 Runtime if Clash Verge Rev is selected and WebView2 is missing.
            bool wantsClash = selected.Any(a => string.Equals(a.id, "clashverge", StringComparison.OrdinalIgnoreCase));
            bool alreadyHasWv2 = selected.Any(a => string.Equals(a.id, "webview2", StringComparison.OrdinalIgnoreCase));
            if (wantsClash && !alreadyHasWv2 && !_tweakSvc.IsWebView2Installed())
            {
                var wv2 = _allApps.FirstOrDefault(a => string.Equals(a.id, "webview2", StringComparison.OrdinalIgnoreCase));
                if (wv2 != null)
                {
                    wv2.IsSelected = true;
                    selected.Insert(0, wv2);
                    AppendLog("[AUTO] Prepended WebView2 Runtime (required by Clash Verge Rev).");
                }
            }
            bool needsWinget = selected.Any(a =>
                !string.Equals(a.type, "direct", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(a.type, "oneshot", StringComparison.OrdinalIgnoreCase));
            if (needsWinget && !_installerSvc.IsWingetAvailable())
            {
                AppendLog("[ERR] winget.exe not found! Install Microsoft Desktop App Installer first.");
                return;
            }
            _isBusy = true;
            BtnInstallSelected.IsEnabled = false;
            ProgInstall.Value = 0;

            for (int i = 0; i < selected.Count; i++)
            {
                var app = selected[i];
                bool isOneShot = string.Equals(app.type, "oneshot", StringComparison.OrdinalIgnoreCase);
                app.Status = isOneShot ? "RUNNING..." : "INSTALLING...";
                bool ok = await _installerSvc.InstallAppAsync(app);
                app.Status = ok ? "[OK]" : "[FAIL]";
                if (ok) app.IsSelected = false;
                ProgInstall.Value = ((i + 1) * 100.0) / selected.Count;
            }

            AppendLog("=== BATCH FINISHED ===");
            UpdateInstallCount();
            BtnInstallSelected.IsEnabled = true;
            _isBusy = false;
        }

        private void BtnRefreshTweaks_Click(object sender, RoutedEventArgs e)
        {
            RefreshTweaks();
            AppendLog("[OK] Refreshed live system states.");
        }

        private void ApplyTweakAction(string id, bool enable)
        {
            string res = "[?] Unknown tweak: " + id;
            switch (id)
            {
                case "wu_pause": res = _tweakSvc.ToggleWindowsUpdatePause(enable); break;
                case "defender": res = _tweakSvc.SetServiceMode("WinDefend", enable ? 2 : 4); break;
                case "spooler":  res = _tweakSvc.SetServiceMode("Spooler", enable ? 2 : 4); break;
                case "bt":       res = _tweakSvc.SetServiceMode("bthserv", enable ? 3 : 4); break;
                case "telemetry":res = _tweakSvc.SetServiceMode("DiagTrack", enable ? 2 : 4); break;
                case "hibernate":res = _tweakSvc.SetHibernation(enable); break;
                case "ctx10":    res = _tweakSvc.SetClassicContextMenu(enable); break;
                case "fastboot":
                    res = _tweakSvc.IsAdmin()
                        ? "Use powercfg / reg to toggle HiberbootEnabled."
                        : "[!] Administrator privileges required.";
                    if (_tweakSvc.IsAdmin())
                    {
                        Process.Start(new ProcessStartInfo("reg.exe", @"add ""HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Power"" /v HiberbootEnabled /t REG_DWORD /d " + (enable ? "1" : "0") + " /f") { UseShellExecute = false, CreateNoWindow = true });
                        res = "[OK] Fast Startup set to " + (enable ? "ON" : "OFF");
                    }
                    break;
                case "hvci":
                    res = _tweakSvc.SetVbsHvci(enable);
                    break;
                case "mouse_raw":
                    res = _tweakSvc.SetRawMouseInput(enable);
                    break;
            }
            AppendLog(res);
            RefreshTweaks();
        }

        private void BtnTweakOn_Click(object sender, RoutedEventArgs e) { var b = sender as Button; if (b != null) ApplyTweakAction(b.Tag as string, true); }
        private void BtnTweakOff_Click(object sender, RoutedEventArgs e) { var b = sender as Button; if (b != null) ApplyTweakAction(b.Tag as string, false); }

        private void BtnStore_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.InstallMicrosoftStore()); }
        private void BtnPower_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.ActivateUltimatePerformance()); }
        private void BtnRestartExplorer_Click(object sender, RoutedEventArgs e)
        {
            foreach (var p in Process.GetProcessesByName("explorer")) { try { p.Kill(); } catch { } }
            Process.Start("explorer.exe");
            AppendLog("[OK] Restarted explorer.exe.");
        }

        private void BtnSlvtBarStart_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.StartOrRestartSlvtBar()); RefreshTweaks(); }
        private void BtnSlvtBarStop_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.StopSlvtBarAndRestoreTaskbar()); RefreshTweaks(); }
        private void BtnSlvtBarAutostart_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.SetSlvtBarAutostart(!_tweakSvc.IsSlvtBarAutostart())); RefreshTweaks(); }
        private async void BtnSlvtBarUpdate_Click(object sender, RoutedEventArgs e)
        {
            BtnSlvtBarUpdate.IsEnabled = false;
            try
            {
                string target = _tweakSvc.FindSlvtBarExe() ?? @"C:\SLVTOS\SlvtBar\slvtbar.exe";
                await _updateSvc.UpdateSlvtBarFromGitHubAsync(target, msg => Dispatcher.Invoke(() => AppendLog(msg)));
                RefreshTweaks();
            }
            finally
            {
                BtnSlvtBarUpdate.IsEnabled = true;
            }
        }

        private async void BtnCompactQuery_Click(object sender, RoutedEventArgs e)
        {
            TxtCompactOsState.Text = "STATE: QUERYING...";
            string state = await Task.Run(() => _tweakSvc.QueryCompactOsState());
            TxtCompactOsState.Text = "STATE: " + state;
            AppendLog("[OK] CompactOS state: " + state);
        }

        private async void BtnCompactOn_Click(object sender, RoutedEventArgs e)
        {
            BtnCompactOn.IsEnabled = false;
            BtnCompactOff.IsEnabled = false;
            AppendLog("[RUN] Enabling CompactOS (may take several minutes)...");
            try
            {
                string res = await Task.Run(() => _tweakSvc.RunCompactOs(true));
                AppendLog(res);
                string state = await Task.Run(() => _tweakSvc.QueryCompactOsState());
                TxtCompactOsState.Text = "STATE: " + state;
            }
            finally
            {
                BtnCompactOn.IsEnabled = true;
                BtnCompactOff.IsEnabled = true;
            }
        }

        private async void BtnCompactOff_Click(object sender, RoutedEventArgs e)
        {
            BtnCompactOn.IsEnabled = false;
            BtnCompactOff.IsEnabled = false;
            AppendLog("[RUN] Disabling CompactOS (may take several minutes)...");
            try
            {
                string res = await Task.Run(() => _tweakSvc.RunCompactOs(false));
                AppendLog(res);
                string state = await Task.Run(() => _tweakSvc.QueryCompactOsState());
                TxtCompactOsState.Text = "STATE: " + state;
            }
            finally
            {
                BtnCompactOn.IsEnabled = true;
                BtnCompactOff.IsEnabled = true;
            }
        }

        private void BtnDns_Click(object sender, RoutedEventArgs e)
        {
            var b = sender as Button;
            if (b != null) AppendLog(_tweakSvc.SetDnsPreset(b.Tag as string ?? "DHCP"));
        }

        private void BtnFlushTemp_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.FlushDnsAndTemp()); }
        private void BtnDismCleanup_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.RunDismCleanup()); }
        private void BtnBgrtStatus_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.LaunchHackBgrt("Status")); }
        private void BtnBgrtInstall_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.LaunchHackBgrt("Install")); }
        private void BtnBgrtRemove_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.LaunchHackBgrt("Uninstall")); }

        private async void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
        {
            BtnCheckUpdate.IsEnabled = false;
            AppendLog("Checking GitHub Releases for updates...");
            try
            {
                var res = await _updateSvc.CheckForUpdateAsync(_settings.githubRepo);
                AppendLog(res.Message);
                if (res.HasUpdate && !string.IsNullOrEmpty(res.DownloadUrl))
                {
                    var ans = MessageBox.Show(
                        "Update available: v" + UpdateService.CurrentVersion + " -> v" + res.LatestVersion + "\n\nDownload and restart SLVTOS ToolHub?",
                        "SLVTOS // UPDATE",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);
                    if (ans == MessageBoxResult.Yes)
                    {
                        bool started = await _updateSvc.DownloadAndApplyUpdateAsync(res.DownloadUrl, msg => Dispatcher.Invoke(() => AppendLog(msg)));
                        if (started) Application.Current.Shutdown();
                    }
                }
            }
            finally
            {
                BtnCheckUpdate.IsEnabled = true;
            }
        }

        private async void BtnSaveConfig_Click(object sender, RoutedEventArgs e)
        {
            _settings.catalogUrl = (TxtCatalogUrl.Text ?? "").Trim();
            _settings.githubRepo = (TxtGithubRepo.Text ?? "").Trim();
            _settings.localCatalogPath = (TxtLocalPath.Text ?? "").Trim();
            _catalogSvc.SaveSettings(_settings);
            AppendLog("[OK] Saved toolhub.config.json (" + CatalogService.GetExeDir() + ")");
            await LoadCatalogAsync(true);
        }

        private void BtnOpenDir_Click(object sender, RoutedEventArgs e)
        {
            Process.Start("explorer.exe", CatalogService.GetExeDir());
        }
    }
}
