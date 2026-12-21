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
        private bool _compactOn = false;
        private bool _safeBootOn = false;

        public MainWindow()
        {
            InitializeComponent();
            _installerSvc.Log += msg => Dispatcher.Invoke(() => AppendLog(msg));

            TxtAdminBadge.Text = _tweakSvc.IsAdmin() ? "[ ADMIN ]" : "[ USER ]";
            TxtAdminBadge.Foreground = _tweakSvc.IsAdmin() ? Brushes.White : new SolidColorBrush(Color.FromRgb(138, 138, 138));

            TxtTitle.Text = "SLVTOS // TOOLHUB v" + UpdateService.CurrentVersion;
            _settings = _catalogSvc.LoadSettings();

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

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            TxtLog.Clear();
        }

        private void StyleStateButton(Button btn, bool active, string label)
        {
            btn.Content = label;
            btn.Style = (Style)FindResource(active ? "MonoBtnPrimary" : "MonoBtn");
        }

        private async Task LoadCatalogAsync(bool preferRemote)
        {
            AppendLog("Loading software catalog...");
            var res = await _catalogSvc.LoadCatalogAsync(_settings, preferRemote);
            _allApps = (res.Catalog.apps ?? new AppEntry[0]).ToList();
            ApplyFilter();
            AppendLog("Loaded " + _allApps.Count + " apps from " + res.Source + ".");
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
                btn.Style = (Style)FindResource(active ? "MonoBtnPrimary" : "MonoBtn");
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
            BtnInstallSelected.Content = "[ INSTALL (" + n + ") ]";
        }

        private void RefreshTweaks()
        {
            ListTweaks.ItemsSource = _tweakSvc.QueryAllStates();
            string exe = _tweakSvc.FindSlvtBarExe();
            bool running = _tweakSvc.IsSlvtBarRunning();
            bool autostart = _tweakSvc.IsSlvtBarAutostart();

            TxtSlvtBarPath.Text = string.IsNullOrEmpty(exe) ? "slvtbar.exe not found" : exe;
            StyleStateButton(BtnSlvtBarToggle, running, running ? "[ ● RUNNING ]" : "[ ○ STOPPED ]");
            StyleStateButton(BtnSlvtBarAutostart, autostart, autostart ? "[ ● AUTOSTART ]" : "[ ○ AUTOSTART ]");
        }

        private async void RefreshCleanupStatesAsync()
        {
            TxtCompactOsState.Text = "CompactOS: checking...";
            TxtSafeBootState.Text = "Safe Boot: checking...";
            var states = await Task.Run(() =>
            {
                string compactLabel = _tweakSvc.QueryCompactOsState();
                bool compact = compactLabel.StartsWith("COMPACT", StringComparison.OrdinalIgnoreCase);
                bool safeBoot = _tweakSvc.IsSafeBootEnabled();
                return Tuple.Create(compactLabel, compact, safeBoot);
            });
            _compactOn = states.Item2;
            _safeBootOn = states.Item3;
            TxtCompactOsState.Text = "CompactOS: " + states.Item1;
            TxtSafeBootState.Text = "Safe Boot: " + (_safeBootOn ? "MINIMAL (ON)" : "NORMAL (OFF)");
            StyleStateButton(BtnCompactToggle, _compactOn, _compactOn ? "[ ● COMPACTOS: ON ]" : "[ ○ COMPACTOS: OFF ]");
            StyleStateButton(BtnSafeBootToggle, _safeBootOn, _safeBootOn ? "[ ● SAFE BOOT: ON ]" : "[ ○ SAFE BOOT: OFF ]");
        }

        private void HighlightNav(string active)
        {
            Button[] btns = { NavSoftware, NavSystem, NavCleanup };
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

            if (active == "cleanup")
                RefreshCleanupStatesAsync();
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

        private void BtnTweakToggle_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var t = btn != null ? btn.Tag as TweakState : null;
            if (t == null) return;
            ApplyTweakAction(t.Id, !t.IsEnabled);
        }

        private void ApplyTweakAction(string id, bool enable)
        {
            string res = "[?] Unknown tweak: " + id;
            switch (id)
            {
                case "wu_pause":  res = _tweakSvc.ToggleWindowsUpdatePause(enable); break;
                case "defender":  res = _tweakSvc.SetServiceMode("WinDefend", enable ? 2 : 4); break;
                case "telemetry": res = _tweakSvc.SetServiceMode("DiagTrack", enable ? 2 : 4); break;
                case "sysmain":   res = _tweakSvc.SetServiceMode("SysMain", enable ? 2 : 4); break;
                case "wsearch":   res = _tweakSvc.SetServiceMode("WSearch", enable ? 2 : 4); break;
                case "spooler":   res = _tweakSvc.SetServiceMode("Spooler", enable ? 2 : 4); break;
                case "bt":        res = _tweakSvc.SetServiceMode("bthserv", enable ? 3 : 4); break;
                case "hibernate": res = _tweakSvc.SetHibernation(enable); break;
                case "fastboot":  res = _tweakSvc.SetFastStartup(enable); break;
                case "hvci":      res = _tweakSvc.SetVbsHvci(enable); break;
                case "hags":      res = _tweakSvc.SetHags(enable); break;
                case "gamedvr":   res = _tweakSvc.SetGameDvr(enable); break;
                case "mouse_raw": res = _tweakSvc.SetRawMouseInput(enable); break;
                case "ctx10":     res = _tweakSvc.SetClassicContextMenu(enable); break;
                case "file_ext":  res = _tweakSvc.SetFileExtensionsAndHidden(enable); break;
                case "no_bing":   res = _tweakSvc.SetDisableBingSearch(enable); break;
            }
            AppendLog(res);
            RefreshTweaks();
        }

        private void BtnSlvtBarToggle_Click(object sender, RoutedEventArgs e)
        {
            AppendLog(_tweakSvc.IsSlvtBarRunning()
                ? _tweakSvc.StopSlvtBarAndRestoreTaskbar()
                : _tweakSvc.StartOrRestartSlvtBar());
            RefreshTweaks();
        }

        private void BtnSlvtBarRestart_Click(object sender, RoutedEventArgs e)
        {
            AppendLog(_tweakSvc.StartOrRestartSlvtBar());
            RefreshTweaks();
        }

        private void BtnSlvtBarAutostart_Click(object sender, RoutedEventArgs e)
        {
            AppendLog(_tweakSvc.SetSlvtBarAutostart(!_tweakSvc.IsSlvtBarAutostart()));
            RefreshTweaks();
        }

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

        private void BtnStore_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.InstallMicrosoftStore()); }
        private void BtnPower_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.ActivateUltimatePerformance()); }
        private void BtnStartupApps_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.OpenStartupApps()); }
        private void BtnHostsFile_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.OpenHostsEditor()); }
        private void BtnEnvVars_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.OpenEnvVariables()); }
        private void BtnRestartExplorer_Click(object sender, RoutedEventArgs e)
        {
            foreach (var p in Process.GetProcessesByName("explorer")) { try { p.Kill(); } catch { } }
            Process.Start("explorer.exe");
            AppendLog("[OK] Restarted explorer.exe.");
        }

        private void BtnRefreshCleanup_Click(object sender, RoutedEventArgs e)
        {
            RefreshCleanupStatesAsync();
            AppendLog("[OK] Refreshing CompactOS & Safe Boot states...");
        }

        private async void BtnCleanTempPrefetch_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("[RUN] Cleaning temp / prefetch & flushing DNS...");
            string res = await Task.Run(() => _tweakSvc.CleanTempAndPrefetch());
            AppendLog(res);
        }

        private async void BtnCleanWuCache_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("[RUN] Clearing Windows Update download cache...");
            string res = await Task.Run(() => _tweakSvc.CleanWindowsUpdateCache());
            AppendLog(res);
        }

        private async void BtnRebuildIconCache_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("[RUN] Rebuilding icon & thumbnail cache...");
            string res = await Task.Run(() => _tweakSvc.RebuildIconAndThumbCache());
            AppendLog(res);
        }

        private void BtnDismCleanup_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.RunDismCleanup()); }

        private async void BtnCompactToggle_Click(object sender, RoutedEventArgs e)
        {
            bool target = !_compactOn;
            BtnCompactToggle.IsEnabled = false;
            AppendLog("[RUN] " + (target ? "Enabling" : "Disabling") + " CompactOS (may take several minutes)...");
            try
            {
                string res = await Task.Run(() => _tweakSvc.RunCompactOs(target));
                AppendLog(res);
                RefreshCleanupStatesAsync();
            }
            finally
            {
                BtnCompactToggle.IsEnabled = true;
            }
        }

        private void BtnSsdTrim_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.RunSsdTrim()); }
        private void BtnSfc_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.RunSystemRepair("sfc")); }
        private void BtnDismRepair_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.RunSystemRepair("dism")); }
        private void BtnDefenderExclude_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.AddSlvtosDefenderExclusion()); }

        private void BtnDns_Click(object sender, RoutedEventArgs e)
        {
            var b = sender as Button;
            if (b != null) AppendLog(_tweakSvc.SetDnsPreset(b.Tag as string ?? "DHCP"));
        }

        private async void BtnResetNet_Click(object sender, RoutedEventArgs e)
        {
            AppendLog("[RUN] Resetting DNS / Winsock / TCP-IP stack...");
            string res = await Task.Run(() => _tweakSvc.ResetNetworkStack());
            AppendLog(res);
        }

        private void BtnSafeBootToggle_Click(object sender, RoutedEventArgs e)
        {
            string res = _tweakSvc.SetSafeBoot(!_safeBootOn);
            AppendLog(res);
            RefreshCleanupStatesAsync();
        }

        private void BtnBackupDrivers_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.BackupHostDrivers()); }

        private void BtnRebootUefi_Click(object sender, RoutedEventArgs e)
        {
            var ans = MessageBox.Show(
                "Reboot immediately into UEFI / BIOS firmware settings?",
                "SLVTOS // UEFI REBOOT",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (ans == MessageBoxResult.Yes)
                AppendLog(_tweakSvc.RebootToUefi());
        }

        private void BtnBgrtStatus_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.LaunchHackBgrt("Status")); }
        private void BtnBgrtInstall_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.LaunchHackBgrt("Install")); }
        private void BtnBgrtRemove_Click(object sender, RoutedEventArgs e) { AppendLog(_tweakSvc.LaunchHackBgrt("Uninstall")); }

        private async void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
        {
            BtnCheckUpdate.IsEnabled = false;
            AppendLog("Checking for updates...");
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
    }
}
