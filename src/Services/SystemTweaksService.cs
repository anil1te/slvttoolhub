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
        public string Value { get; set; }
        public bool IsEnabled { get; set; }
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
            list.Add(new TweakState { Id = "wu_pause", Label = "Windows Update Pause (2077)", IsEnabled = IsWindowsUpdatePaused(), Value = IsWindowsUpdatePaused() ? "PAUSED [2077]" : "ACTIVE" });
            list.Add(new TweakState { Id = "defender", Label = "Windows Defender Service", IsEnabled = IsServiceEnabled("WinDefend"), Value = GetServiceStartLabel("WinDefend") });
            list.Add(new TweakState { Id = "spooler", Label = "Print Spooler (Spooler)", IsEnabled = IsServiceEnabled("Spooler"), Value = GetServiceStartLabel("Spooler") });
            list.Add(new TweakState { Id = "bt", Label = "Bluetooth Support (bthserv)", IsEnabled = IsServiceEnabled("bthserv"), Value = GetServiceStartLabel("bthserv") });
            list.Add(new TweakState { Id = "hibernate", Label = "Hibernation (hiberfil.sys)", IsEnabled = IsHibernationEnabled(), Value = IsHibernationEnabled() ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "fastboot", Label = "Fast Startup (HiberbootEnabled)", IsEnabled = ReadDwordLM(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 1) == 1, Value = ReadDwordLM(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 1) == 1 ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "hvci", Label = "Core Isolation (HVCI)", IsEnabled = ReadDwordLM(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0) == 1, Value = ReadDwordLM(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0) == 1 ? "ON" : "OFF" });
            list.Add(new TweakState { Id = "ctx10", Label = "Classic Win10 Context Menu", IsEnabled = IsClassicContextMenu(), Value = IsClassicContextMenu() ? "CLASSIC" : "WIN11" });
            list.Add(new TweakState { Id = "telemetry", Label = "Telemetry (DiagTrack)", IsEnabled = IsServiceEnabled("DiagTrack"), Value = GetServiceStartLabel("DiagTrack") });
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
