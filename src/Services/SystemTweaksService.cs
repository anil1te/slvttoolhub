using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using Microsoft.Win32;

namespace SlvtToolHub.Services
{
    public class TweakState
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public string Hint { get; set; }
        public string Value { get; set; }
        public bool IsEnabled { get; set; }
        public string StateBadge
        {
            get
            {
                string val = string.IsNullOrEmpty(Value) ? (IsEnabled ? "ON" : "OFF") : Value;
                return (IsEnabled ? "● " : "○ ") + val;
            }
        }
    }

    public class SystemTweaksService
    {
        public bool IsAdmin()
        {
            try
            {
                var id = WindowsIdentity.GetCurrent();
                var p = new WindowsPrincipal(id);
                return p.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        public List<TweakState> QueryAllStates()
        {
            var list = new List<TweakState>();
            bool wuPaused = IsWindowsUpdatePaused();
            bool defOn = IsServiceEnabled("WinDefend");
            bool telOn = IsServiceEnabled("DiagTrack");
            bool sysmainOn = IsServiceEnabled("SysMain");
            bool wsearchOn = IsServiceEnabled("WSearch");
            bool spoolOn = IsServiceEnabled("Spooler");
            bool btOn = IsServiceEnabled("bthserv");
            bool hibOn = IsHibernationEnabled();
            bool fastOn = ReadDwordLM(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 1) == 1;
            bool hvciOn = IsVbsHvciEnabled();
            bool hagsOn = ReadDwordLM(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 1) == 2;
            bool dvrOn = ReadDwordCU(@"System\GameConfigStore", "GameDVR_Enabled", 0) == 1;
            bool rawOn = IsRawMouseInput();
            bool ctxOn = IsClassicContextMenu();
            bool extOn = ReadDwordCU(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 1) == 0;
            bool noBingOn = ReadDwordCU(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 0) == 1;

            list.Add(new TweakState { Id = "wu_pause", Label = "Pause Windows Update", Hint = "Freeze updates until 2077", IsEnabled = wuPaused, Value = wuPaused ? "PAUSED" : "ACTIVE" });
            list.Add(new TweakState { Id = "defender", Label = "Windows Defender", Hint = "WinDefend service", IsEnabled = defOn, Value = defOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "telemetry", Label = "Telemetry (DiagTrack)", Hint = "Diagnostic tracking service", IsEnabled = telOn, Value = telOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "sysmain", Label = "SysMain (Superfetch)", Hint = "RAM preloader service", IsEnabled = sysmainOn, Value = sysmainOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "wsearch", Label = "Windows Search Indexer", Hint = "WSearch background indexing", IsEnabled = wsearchOn, Value = wsearchOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "spooler", Label = "Print Spooler", Hint = "Spooler printing service", IsEnabled = spoolOn, Value = spoolOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "bt", Label = "Bluetooth Service", Hint = "bthserv radio support", IsEnabled = btOn, Value = btOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "hibernate", Label = "Hibernation", Hint = "hiberfil.sys power state", IsEnabled = hibOn, Value = hibOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "fastboot", Label = "Fast Startup", Hint = "Hiberboot hybrid kernel", IsEnabled = fastOn, Value = fastOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "hvci", Label = "Core Isolation (VBS)", Hint = "HVCI + VBS memory guard", IsEnabled = hvciOn, Value = hvciOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "hags", Label = "GPU Scheduling (HAGS)", Hint = "HwSchMode=2 (reboot)", IsEnabled = hagsOn, Value = hagsOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "gamedvr", Label = "Game Bar & GameDVR", Hint = "Background capture", IsEnabled = dvrOn, Value = dvrOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "mouse_raw", Label = "Raw Mouse Input 1:1", Hint = "Disable pointer accel", IsEnabled = rawOn, Value = rawOn ? "RAW" : "DEF" });
            list.Add(new TweakState { Id = "ctx10", Label = "Classic Context Menu", Hint = "Win10 full right-click", IsEnabled = ctxOn, Value = ctxOn ? "WIN10" : "WIN11" });
            list.Add(new TweakState { Id = "file_ext", Label = "Show File Extensions", Hint = "Explorer extensions & hidden", IsEnabled = extOn, Value = extOn ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "no_bing", Label = "Block Start Web Search", Hint = "Disable Bing in Start menu", IsEnabled = noBingOn, Value = noBingOn ? "ON" : "OFF" });
            return list;
        }

        private bool IsWindowsUpdatePaused()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", false))
                {
                    if (k == null) return false;
                    var exp = k.GetValue("PauseUpdatesExpiryTime") as string;
                    return !string.IsNullOrEmpty(exp) && exp.StartsWith("2077", StringComparison.Ordinal);
                }
            }
            catch { return false; }
        }

        private bool IsServiceEnabled(string name)
        {
            int start = ReadDwordLM(@"SYSTEM\CurrentControlSet\Services\" + name, "Start", -1);
            return start == 2 || start == 3;
        }

        private string GetServiceStartLabel(string name)
        {
            int start = ReadDwordLM(@"SYSTEM\CurrentControlSet\Services\" + name, "Start", -1);
            if (start == 2) return "AUTO";
            if (start == 3) return "MANUAL";
            if (start == 4) return "DISABLED";
            return "MISSING";
        }

        private bool IsHibernationEnabled()
        {
            return ReadDwordLM(@"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled", 0) == 1;
        }

        private bool IsClassicContextMenu()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", false))
                    return k != null;
            }
            catch { return false; }
        }

        private bool IsVbsHvciEnabled()
        {
            int hvci = ReadDwordLM(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0);
            int vbs = ReadDwordLM(@"SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity", 0);
            return hvci == 1 || vbs == 1;
        }

        private bool IsRawMouseInput()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Mouse", false))
                {
                    if (k == null) return false;
                    return string.Equals(k.GetValue("MouseSpeed") as string, "0", StringComparison.Ordinal)
                        && string.Equals(k.GetValue("MouseThreshold1") as string, "0", StringComparison.Ordinal)
                        && string.Equals(k.GetValue("MouseThreshold2") as string, "0", StringComparison.Ordinal);
                }
            }
            catch { return false; }
        }

        public bool IsWebView2Installed()
        {
            string[] paths = new string[]
            {
                @"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}",
                @"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"
            };
            foreach (var p in paths)
            {
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(p, false))
                    {
                        var pv = k != null ? k.GetValue("pv") as string : null;
                        if (!string.IsNullOrWhiteSpace(pv) && pv != "0.0.0.0") return true;
                    }
                }
                catch { }
            }
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}", false))
                {
                    var pv = k != null ? k.GetValue("pv") as string : null;
                    if (!string.IsNullOrWhiteSpace(pv) && pv != "0.0.0.0") return true;
                }
            }
            catch { }
            return false;
        }

        public string FindSlvtBarExe()
        {
            string[] candidates = new string[]
            {
                @"C:\SLVTOS\SlvtBar\slvtbar.exe",
                @"C:\slvtos\slvtbar\dist\slvtbar.exe",
                Path.Combine(CatalogService.GetExeDir(), "slvtbar.exe"),
                Path.Combine(CatalogService.GetExeDir(), "..", "SlvtBar", "slvtbar.exe")
            };
            foreach (var p in candidates)
            {
                try
                {
                    string full = Path.GetFullPath(p);
                    if (File.Exists(full)) return full;
                }
                catch { }
            }
            return null;
        }

        public bool IsSlvtBarRunning()
        {
            try { return Process.GetProcessesByName("slvtbar").Length > 0; }
            catch { return false; }
        }

        public bool IsSlvtBarAutostart()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (k == null) return false;
                    return !string.IsNullOrWhiteSpace(k.GetValue("SlvtBar") as string);
                }
            }
            catch { return false; }
        }

        public string StartOrRestartSlvtBar()
        {
            string exe = FindSlvtBarExe();
            if (string.IsNullOrEmpty(exe)) return "[!] slvtbar.exe not found (checked C:\\SLVTOS\\SlvtBar & C:\\slvtos\\slvtbar\\dist).";
            try
            {
                if (IsSlvtBarRunning())
                {
                    RunCmd(exe, "--quit");
                    System.Threading.Thread.Sleep(600);
                    foreach (var p in Process.GetProcessesByName("slvtbar"))
                    {
                        try { if (!p.WaitForExit(1500)) p.Kill(); } catch { }
                    }
                }
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
                return "[OK] Launched SLVTBAR: " + exe;
            }
            catch (Exception ex)
            {
                return "[ERR] Failed to start SLVTBAR: " + ex.Message;
            }
        }

        public string StopSlvtBarAndRestoreTaskbar()
        {
            try
            {
                string exe = FindSlvtBarExe();
                if (!string.IsNullOrEmpty(exe) && IsSlvtBarRunning())
                {
                    RunCmd(exe, "--quit");
                    System.Threading.Thread.Sleep(500);
                }
                foreach (var p in Process.GetProcessesByName("slvtbar"))
                {
                    try { p.Kill(); } catch { }
                }
                if (Process.GetProcessesByName("explorer").Length == 0)
                {
                    Process.Start("explorer.exe");
                }
                return "[OK] SLVTBAR stopped; Windows taskbar restored.";
            }
            catch (Exception ex)
            {
                return "[ERR] Failed to stop SLVTBAR: " + ex.Message;
            }
        }

        public string SetSlvtBarAutostart(bool enable)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (k == null) return "[ERR] Cannot open HKCU Run key.";
                    if (enable)
                    {
                        string exe = FindSlvtBarExe();
                        if (string.IsNullOrEmpty(exe)) return "[!] slvtbar.exe not found; cannot enable autostart.";
                        k.SetValue("SlvtBar", "\"" + exe + "\"", RegistryValueKind.String);
                        return "[OK] SLVTBAR autostart ENABLED (" + exe + ").";
                    }
                    k.DeleteValue("SlvtBar", false);
                    return "[OK] SLVTBAR autostart DISABLED.";
                }
            }
            catch (Exception ex)
            {
                return "[ERR] Autostart toggle failed: " + ex.Message;
            }
        }

        private int ReadDwordLM(string subKey, string name, int fallback)
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(subKey, false))
                {
                    if (k == null) return fallback;
                    var v = k.GetValue(name);
                    if (v is int) return (int)v;
                    return fallback;
                }
            }
            catch { return fallback; }
        }

        private int ReadDwordCU(string subKey, string name, int fallback)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(subKey, false))
                {
                    if (k == null) return fallback;
                    var v = k.GetValue(name);
                    if (v is int) return (int)v;
                    return fallback;
                }
            }
            catch { return fallback; }
        }

        public string ToggleWindowsUpdatePause(bool pause)
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            if (pause)
            {
                RunCmd("reg", @"add ""HKLM\SOFTWARE\Microsoft\WindowsUpdate\UpdatePolicy\Settings"" /v PausedFeatureStatus /t REG_DWORD /d 2 /f");
                RunCmd("reg", @"add ""HKLM\SOFTWARE\Microsoft\WindowsUpdate\UpdatePolicy\Settings"" /v PausedQualityStatus /t REG_DWORD /d 2 /f");
                RunCmd("reg", @"add ""HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings"" /v PauseUpdatesExpiryTime /t REG_SZ /d ""2077-01-01T10:38:56Z"" /f");
                RunCmd("reg", @"add ""HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings"" /v PauseFeatureUpdatesEndTime /t REG_SZ /d ""2077-01-01T10:38:56Z"" /f");
                RunCmd("reg", @"add ""HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings"" /v PauseQualityUpdatesEndTime /t REG_SZ /d ""2077-01-01T10:38:56Z"" /f");
                RunCmd("reg", @"add ""HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU"" /v NoAutoUpdate /t REG_DWORD /d 1 /f");
                return "[OK] Windows Update paused until 2077.";
            }
            else
            {
                RunCmd("reg", @"delete ""HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings"" /v PauseUpdatesExpiryTime /f");
                RunCmd("reg", @"delete ""HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings"" /v PauseFeatureUpdatesEndTime /f");
                RunCmd("reg", @"delete ""HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings"" /v PauseQualityUpdatesEndTime /f");
                RunCmd("reg", @"add ""HKLM\SOFTWARE\Microsoft\WindowsUpdate\UpdatePolicy\Settings"" /v PausedFeatureStatus /t REG_DWORD /d 0 /f");
                RunCmd("reg", @"add ""HKLM\SOFTWARE\Microsoft\WindowsUpdate\UpdatePolicy\Settings"" /v PausedQualityStatus /t REG_DWORD /d 0 /f");
                RunCmd("reg", @"delete ""HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU"" /v NoAutoUpdate /f");
                return "[OK] Windows Update resumed.";
            }
        }

        public string SetServiceMode(string serviceName, int startType)
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            RunCmd("reg", string.Format(@"add ""HKLM\SYSTEM\CurrentControlSet\Services\{0}"" /v Start /t REG_DWORD /d {1} /f", serviceName, startType));
            if (startType == 4) RunCmd("sc", "stop " + serviceName);
            else if (startType == 2) RunCmd("sc", "start " + serviceName);
            return "[OK] Service " + serviceName + " set to Start=" + startType;
        }

        public string SetClassicContextMenu(bool classic)
        {
            if (classic)
                RunCmd("reg", @"add ""HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32"" /f /ve");
            else
                RunCmd("reg", @"delete ""HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}"" /f");
            return "[OK] Context menu set to " + (classic ? "CLASSIC (Win10)" : "MODERN (Win11)") + ". Restart Explorer to apply.";
        }

        public string SetHibernation(bool enable)
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            RunCmd("powercfg", enable ? "/h on" : "/h off");
            return "[OK] Hibernation turned " + (enable ? "ON" : "OFF");
        }

        public string ActivateUltimatePerformance()
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            RunCmd("powercfg", "-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61");
            return "[OK] Ultimate Performance scheme duplicated. Select it in Power Options.";
        }

        public string InstallMicrosoftStore()
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            Process.Start(new ProcessStartInfo("wsreset.exe", "-i") { UseShellExecute = true });
            return "[OK] Triggered wsreset -i (Microsoft Store background install).";
        }

        public string FlushDnsAndTemp()
        {
            RunCmd("ipconfig", "/flushdns");
            int removed = 0;
            try
            {
                string tmp = Path.GetTempPath();
                foreach (var f in Directory.GetFiles(tmp))
                {
                    try { File.Delete(f); removed++; } catch { }
                }
            }
            catch { }
            return "[OK] DNS flushed; cleared " + removed + " temp files.";
        }

        public string RunDismCleanup()
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            Process.Start(new ProcessStartInfo("cmd.exe", "/k dism /online /cleanup-image /startcomponentcleanup /resetbase") { UseShellExecute = true });
            return "[OK] Launched WinSxS component cleanup in new window.";
        }

        public string SetVbsHvci(bool enable)
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            string v = enable ? "1" : "0";
            RunCmd("reg", @"add ""HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard"" /v EnableVirtualizationBasedSecurity /t REG_DWORD /d " + v + " /f");
            RunCmd("reg", @"add ""HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity"" /v Enabled /t REG_DWORD /d " + v + " /f");
            return "[OK] VBS + HVCI set to " + (enable ? "ON" : "OFF") + " (reboot required).";
        }

        public string SetRawMouseInput(bool raw)
        {
            string val = raw ? "0" : "1";
            string t1 = raw ? "0" : "6";
            string t2 = raw ? "0" : "10";
            RunCmd("reg", @"add ""HKCU\Control Panel\Mouse"" /v MouseSpeed /t REG_SZ /d """ + val + @""" /f");
            RunCmd("reg", @"add ""HKCU\Control Panel\Mouse"" /v MouseThreshold1 /t REG_SZ /d """ + t1 + @""" /f");
            RunCmd("reg", @"add ""HKCU\Control Panel\Mouse"" /v MouseThreshold2 /t REG_SZ /d """ + t2 + @""" /f");
            return "[OK] Mouse input set to " + (raw ? "RAW 1:1 (no acceleration)" : "WINDOWS DEFAULT") + " (re-login to fully apply).";
        }

        public string QueryCompactOsState()
        {
            string output = RunCmdCapture("compact.exe", "/CompactOS:query", 15000);
            if (string.IsNullOrWhiteSpace(output)) return "UNKNOWN";
            if (output.IndexOf("is in the Compact state", StringComparison.OrdinalIgnoreCase) >= 0) return "COMPACT (ON)";
            if (output.IndexOf("not in the Compact state", StringComparison.OrdinalIgnoreCase) >= 0) return "STANDARD (OFF)";
            return output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0].Trim();
        }

        public string RunCompactOs(bool enable)
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            string arg = enable ? "/CompactOS:always" : "/CompactOS:never";
            string output = RunCmdCapture("compact.exe", arg, 600000);
            return "[OK] compact " + arg + " finished. " + (string.IsNullOrWhiteSpace(output) ? "" : output.Replace("\r", " ").Replace("\n", " ").Trim());
        }

        public string SetFastStartup(bool enable)
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            RunCmd("reg", @"add ""HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Power"" /v HiberbootEnabled /t REG_DWORD /d " + (enable ? "1" : "0") + " /f");
            return "[OK] Fast Startup set to " + (enable ? "ON" : "OFF") + ".";
        }

        public string SetHags(bool enable)
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            RunCmd("reg", @"add ""HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers"" /v HwSchMode /t REG_DWORD /d " + (enable ? "2" : "1") + " /f");
            return "[OK] GPU Scheduling (HAGS) set to " + (enable ? "ON" : "OFF") + " (reboot required).";
        }

        public string SetGameDvr(bool enable)
        {
            string v = enable ? "1" : "0";
            RunCmd("reg", @"add ""HKCU\System\GameConfigStore"" /v GameDVR_Enabled /t REG_DWORD /d " + v + " /f");
            RunCmd("reg", @"add ""HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\GameDVR"" /v AppCaptureEnabled /t REG_DWORD /d " + v + " /f");
            return "[OK] Game Bar & GameDVR set to " + (enable ? "ON" : "OFF") + ".";
        }

        public string SetFileExtensionsAndHidden(bool show)
        {
            RunCmd("reg", @"add ""HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"" /v HideFileExt /t REG_DWORD /d " + (show ? "0" : "1") + " /f");
            RunCmd("reg", @"add ""HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"" /v Hidden /t REG_DWORD /d " + (show ? "1" : "2") + " /f");
            return "[OK] File extensions & hidden files: " + (show ? "VISIBLE" : "HIDDEN") + ". Restart Explorer to apply.";
        }

        public string SetDisableBingSearch(bool disable)
        {
            RunCmd("reg", @"add ""HKCU\Software\Policies\Microsoft\Windows\Explorer"" /v DisableSearchBoxSuggestions /t REG_DWORD /d " + (disable ? "1" : "0") + " /f");
            return "[OK] Start web search (Bing): " + (disable ? "BLOCKED" : "ALLOWED") + ". Restart Explorer to apply.";
        }

        public string OpenHostsEditor()
        {
            try
            {
                string hosts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\etc\hosts");
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + hosts + "\"") { UseShellExecute = true, Verb = "runas" });
                return "[OK] Opened hosts file in Notepad (Admin).";
            }
            catch (Exception ex) { return "[ERR] Failed to open hosts file: " + ex.Message; }
        }

        public string OpenStartupApps()
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true });
                return "[OK] Opened Startup Apps settings.";
            }
            catch (Exception ex) { return "[ERR] Failed to open Startup Apps: " + ex.Message; }
        }

        public string OpenEnvVariables()
        {
            try
            {
                Process.Start(new ProcessStartInfo("rundll32.exe", "sysdm.cpl,EditEnvironmentVariables") { UseShellExecute = true });
                return "[OK] Opened Environment Variables dialog.";
            }
            catch (Exception ex) { return "[ERR] Failed to open Environment Variables: " + ex.Message; }
        }

        public string SetDnsPreset(string preset)
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            string ps;
            if (string.Equals(preset, "DHCP", StringComparison.OrdinalIgnoreCase))
            {
                ps = "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ResetServerAddresses }";
            }
            else if (preset == "1.1.1.1")
            {
                ps = "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses @('1.1.1.1','1.0.0.1') }";
            }
            else if (preset == "9.9.9.9")
            {
                ps = "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses @('9.9.9.9','149.112.112.112') }";
            }
            else if (preset == "8.8.8.8")
            {
                ps = "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses @('8.8.8.8','8.8.4.4') }";
            }
            else if (string.Equals(preset, "ADGUARD", StringComparison.OrdinalIgnoreCase))
            {
                ps = "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses @('94.140.14.14','94.140.15.15') }";
            }
            else
            {
                return "[!] Unknown DNS preset: " + preset;
            }
            RunCmd("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"");
            RunCmd("ipconfig", "/flushdns");
            return "[OK] DNS applied on active adapters: " + preset + " (cache flushed).";
        }

        public bool IsCompactOsEnabled()
        {
            return QueryCompactOsState().StartsWith("COMPACT", StringComparison.OrdinalIgnoreCase);
        }

        public string CleanTempAndPrefetch()
        {
            RunCmd("ipconfig", "/flushdns");
            long freedBytes = 0;
            int removed = 0;
            var dirs = new List<string> { Path.GetTempPath(), @"C:\Windows\Temp" };
            if (IsAdmin()) dirs.Add(@"C:\Windows\Prefetch");

            foreach (var dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                try
                {
                    foreach (var f in Directory.GetFiles(dir))
                    {
                        try
                        {
                            long len = new FileInfo(f).Length;
                            File.Delete(f);
                            freedBytes += len;
                            removed++;
                        }
                        catch { }
                    }
                    foreach (var sub in Directory.GetDirectories(dir))
                    {
                        try
                        {
                            freedBytes += DirSizeSafe(sub);
                            Directory.Delete(sub, true);
                            removed++;
                        }
                        catch { }
                    }
                }
                catch { }
            }
            double mb = freedBytes / (1024.0 * 1024.0);
            return string.Format("[OK] DNS flushed; cleaned {0} items ({1:F1} MB freed).", removed, mb);
        }

        public string CleanWindowsUpdateCache()
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            RunCmd("net", "stop wuauserv");
            RunCmd("net", "stop bits");
            long freedBytes = 0;
            int removed = 0;
            string dlDir = @"C:\Windows\SoftwareDistribution\Download";
            if (Directory.Exists(dlDir))
            {
                try
                {
                    foreach (var f in Directory.GetFiles(dlDir))
                    {
                        try { freedBytes += new FileInfo(f).Length; File.Delete(f); removed++; } catch { }
                    }
                    foreach (var sub in Directory.GetDirectories(dlDir))
                    {
                        try { freedBytes += DirSizeSafe(sub); Directory.Delete(sub, true); removed++; } catch { }
                    }
                }
                catch { }
            }
            if (!IsWindowsUpdatePaused()) RunCmd("net", "start wuauserv");
            double mb = freedBytes / (1024.0 * 1024.0);
            return string.Format("[OK] Windows Update cache cleared: {0} items ({1:F1} MB freed).", removed, mb);
        }

        public string RebuildIconAndThumbCache()
        {
            int removed = 0;
            try
            {
                foreach (var p in Process.GetProcessesByName("explorer")) { try { p.Kill(); p.WaitForExit(2000); } catch { } }
                string expDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer");
                if (Directory.Exists(expDir))
                {
                    foreach (var pattern in new[] { "iconcache*.db", "thumbcache*.db" })
                    {
                        foreach (var f in Directory.GetFiles(expDir, pattern))
                        {
                            try { File.Delete(f); removed++; } catch { }
                        }
                    }
                }
                Process.Start("explorer.exe");
                return "[OK] Rebuilt icon/thumb cache (" + removed + " db files removed).";
            }
            catch (Exception ex)
            {
                try { if (Process.GetProcessesByName("explorer").Length == 0) Process.Start("explorer.exe"); } catch { }
                return "[ERR] Icon cache rebuild failed: " + ex.Message;
            }
        }

        public string RunSsdTrim()
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            Process.Start(new ProcessStartInfo("cmd.exe", "/c defrag C: /O & pause") { UseShellExecute = true });
            return "[OK] Launched SSD TRIM / Optimize (defrag C: /O).";
        }

        public string RunSystemRepair(string mode)
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            if (string.Equals(mode, "sfc", StringComparison.OrdinalIgnoreCase))
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/k sfc /scannow") { UseShellExecute = true });
                return "[OK] Launched SFC /scannow in new window.";
            }
            Process.Start(new ProcessStartInfo("cmd.exe", "/k dism /online /cleanup-image /restorehealth") { UseShellExecute = true });
            return "[OK] Launched DISM /RestoreHealth in new window.";
        }

        public string AddSlvtosDefenderExclusion()
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            RunCmd("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"Add-MpPreference -ExclusionPath 'C:\\SLVTOS','C:\\slvtos' -ErrorAction SilentlyContinue\"");
            return "[OK] Added C:\\SLVTOS & C:\\slvtos to Defender exclusions.";
        }

        public string ResetNetworkStack()
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            RunCmd("ipconfig", "/flushdns");
            RunCmd("netsh", "winsock reset");
            RunCmd("netsh", "int ip reset");
            return "[OK] Network stack reset (DNS/Winsock/TCP-IP). Reboot recommended.";
        }

        public bool IsSafeBootEnabled()
        {
            string outText = RunCmdCapture("bcdedit.exe", "/enum {current}", 5000);
            return !string.IsNullOrEmpty(outText) && outText.IndexOf("safeboot", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public string SetSafeBoot(bool enable)
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            if (enable)
                RunCmd("bcdedit.exe", "/set {current} safeboot minimal");
            else
                RunCmd("bcdedit.exe", "/deletevalue {current} safeboot");
            return "[OK] Safe Boot (minimal) set to " + (enable ? "ON (next reboot)" : "OFF") + ".";
        }

        public string BackupHostDrivers()
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            string dest = @"C:\SLVTOS\DriversBackup_" + DateTime.Now.ToString("yyyyMMdd_HHmm");
            try
            {
                Directory.CreateDirectory(dest);
                string installerCmd = Path.Combine(dest, "Install-Drivers.cmd");
                File.WriteAllText(installerCmd,
                    "@echo off\r\n" +
                    "echo Installing backed-up drivers from %~dp0 ...\r\n" +
                    "pnputil /add-driver \"%~dp0*.inf\" /subdirs /install\r\n" +
                    "pause\r\n");
                Process.Start(new ProcessStartInfo("cmd.exe", "/k dism.exe /online /export-driver /destination:\"" + dest + "\"") { UseShellExecute = true });
                return "[OK] Exporting host drivers to " + dest + " (+ Install-Drivers.cmd).";
            }
            catch (Exception ex)
            {
                return "[ERR] Driver backup failed: " + ex.Message;
            }
        }

        public string RebootToUefi()
        {
            if (!IsAdmin()) return "[!] Administrator privileges required.";
            RunCmd("shutdown.exe", "/r /fw /t 3");
            return "[OK] Rebooting into UEFI firmware in 3 seconds...";
        }

        private long DirSizeSafe(string path)
        {
            long sum = 0;
            try
            {
                foreach (var f in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                {
                    try { sum += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
            return sum;
        }

        private string RunCmdCapture(string exe, string args, int timeoutMs)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(timeoutMs);
                    return string.IsNullOrWhiteSpace(stdout) ? stderr : stdout;
                }
            }
            catch (Exception ex) { return "ERR: " + ex.Message; }
        }

        public string LaunchHackBgrt(string action)
        {
            string[] candidates = new string[]
            {
                @"C:\SLVTOS\HackBGRT\Install-BootLogo.ps1",
                @"C:\slvtos\branding\hackbgrt\Install-BootLogo.ps1",
                Path.Combine(CatalogService.GetExeDir(), "HackBGRT", "Install-BootLogo.ps1")
            };
            foreach (var p in candidates)
            {
                if (File.Exists(p))
                {
                    Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + p + "\" -Action " + action) { UseShellExecute = true, Verb = "runas" });
                    return "[OK] Launched HackBGRT (" + action + ").";
                }
            }
            return "[!] Install-BootLogo.ps1 not found.";
        }

        private void RunCmd(string exe, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(10000);
                }
            }
            catch { }
        }
    }
}
