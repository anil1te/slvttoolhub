using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SlvtToolHub.Services
{
    public class UpdateCheckResult
    {
        public bool IsConfigured { get; set; }
        public bool HasUpdate { get; set; }
        public string LatestVersion { get; set; }
        public string ReleaseUrl { get; set; }
        public string DownloadUrl { get; set; }
        public string Message { get; set; }
    }

    public class UpdateService
    {
        public const string CurrentVersion = "1.2.0";

        public async Task<UpdateCheckResult> CheckForUpdateAsync(string githubRepo)
        {
            string repo = (githubRepo ?? "").Trim().Trim('/');
            if (string.IsNullOrEmpty(repo) || repo.Contains("<user>") || !repo.Contains("/"))
            {
                return new UpdateCheckResult
                {
                    IsConfigured = false,
                    Message = "[!] GitHub repo not configured (set owner/repo in [04] CONFIG)."
                };
            }

            try
            {
                string apiUrl = "https://api.github.com/repos/" + repo + "/releases/latest";
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("SLVTOS-ToolHub/" + CurrentVersion);
                    string raw = await http.GetStringAsync(apiUrl).ConfigureAwait(false);
                    using (var doc = JsonDocument.Parse(raw))
                    {
                        var root = doc.RootElement;
                        string tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() : "";
                        string htmlUrl = root.TryGetProperty("html_url", out var htmlEl) ? htmlEl.GetString() : "";
                        string dlUrl = "";

                        if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var asset in assetsEl.EnumerateArray())
                            {
                                string name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() : "";
                                if (string.Equals(name, "SlvtToolHub.exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    dlUrl = asset.TryGetProperty("browser_download_url", out var uEl) ? uEl.GetString() : "";
                                    break;
                                }
                            }
                        }

                        string cleanTag = (tag ?? "").TrimStart('v', 'V');
                        bool hasUpdate = false;
                        if (Version.TryParse(cleanTag, out var latestVer) && Version.TryParse(CurrentVersion, out var curVer))
                        {
                            hasUpdate = latestVer > curVer;
                        }

                        if (!hasUpdate)
                        {
                            return new UpdateCheckResult
                            {
                                IsConfigured = true,
                                HasUpdate = false,
                                LatestVersion = cleanTag,
                                ReleaseUrl = htmlUrl,
                                Message = "[OK] Up to date (v" + CurrentVersion + ")."
                            };
                        }

                        return new UpdateCheckResult
                        {
                            IsConfigured = true,
                            HasUpdate = true,
                            LatestVersion = cleanTag,
                            ReleaseUrl = htmlUrl,
                            DownloadUrl = dlUrl,
                            Message = "[!] Update available: v" + CurrentVersion + " -> v" + cleanTag +
                                (string.IsNullOrEmpty(dlUrl) ? " (SlvtToolHub.exe asset not found in release)" : "")
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                return new UpdateCheckResult
                {
                    IsConfigured = true,
                    Message = "[ERR] Update check failed: " + ex.Message
                };
            }
        }

        public async Task<bool> UpdateSlvtBarFromGitHubAsync(string targetExePath, Action<string> log)
        {
            const string apiUrl = "https://api.github.com/repos/anil1te/slvtbar/releases/latest";
            try
            {
                if (log != null) log("[GET] Checking GitHub Releases for anil1te/slvtbar ...");
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("SLVTOS-ToolHub/" + CurrentVersion);
                    string raw = await http.GetStringAsync(apiUrl).ConfigureAwait(false);
                    string tag = "";
                    string dlUrl = "";
                    using (var doc = JsonDocument.Parse(raw))
                    {
                        var root = doc.RootElement;
                        tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() : "";
                        if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var asset in assetsEl.EnumerateArray())
                            {
                                string name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() : "";
                                if (string.Equals(name, "slvtbar.exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    dlUrl = asset.TryGetProperty("browser_download_url", out var uEl) ? uEl.GetString() : "";
                                    break;
                                }
                            }
                        }
                    }

                    if (string.IsNullOrEmpty(dlUrl))
                    {
                        if (log != null) log("[!] No slvtbar.exe asset found in latest release (" + (tag ?? "none") + ").");
                        return false;
                    }

                    string dest = string.IsNullOrWhiteSpace(targetExePath) ? @"C:\SLVTOS\SlvtBar\slvtbar.exe" : targetExePath;
                    string destDir = Path.GetDirectoryName(dest);
                    if (!Directory.Exists(destDir)) Directory.CreateDirectory(destDir);
                    string tmp = dest + ".new";

                    if (log != null) log("[GET] Downloading slvtbar.exe (" + tag + ") ...");
                    byte[] data = await http.GetByteArrayAsync(dlUrl).ConfigureAwait(false);
                    File.WriteAllBytes(tmp, data);

                    if (File.Exists(dest))
                    {
                        try
                        {
                            var q = Process.Start(new ProcessStartInfo(dest, "--quit") { UseShellExecute = false, CreateNoWindow = true });
                            if (q != null) q.WaitForExit(3000);
                        }
                        catch { }
                        System.Threading.Thread.Sleep(400);
                        foreach (var p in Process.GetProcessesByName("slvtbar"))
                        {
                            try { if (!p.WaitForExit(1500)) p.Kill(); } catch { }
                        }
                    }

                    if (File.Exists(dest)) File.Delete(dest);
                    File.Move(tmp, dest);
                    Process.Start(new ProcessStartInfo(dest) { UseShellExecute = true, WorkingDirectory = destDir });
                    if (log != null) log("[OK] SLVTBAR updated to " + tag + " and restarted.");
                    return true;
                }
            }
            catch (Exception ex)
            {
                if (log != null) log("[ERR] SLVTBAR update failed: " + ex.Message);
                return false;
            }
        }

        public async Task<bool> DownloadAndApplyUpdateAsync(string downloadUrl, Action<string> log)
        {
            if (string.IsNullOrWhiteSpace(downloadUrl)) return false;

            string exeDir = CatalogService.GetExeDir();
            string curExe = Path.Combine(exeDir, "SlvtToolHub.exe");
            string newExe = Path.Combine(exeDir, "SlvtToolHub.new.exe");

            try
            {
                if (log != null) log("[GET] Downloading SlvtToolHub.new.exe ...");
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("SLVTOS-ToolHub/" + CurrentVersion);
                    byte[] data = await http.GetByteArrayAsync(downloadUrl).ConfigureAwait(false);
                    File.WriteAllBytes(newExe, data);
                }

                string scriptPath = Path.Combine(Path.GetTempPath(), "slvt_selfupdate.cmd");
                string script =
                    "@echo off\r\n" +
                    "timeout /t 2 /nobreak >nul\r\n" +
                    "move /y \"" + newExe + "\" \"" + curExe + "\" >nul\r\n" +
                    "start \"\" \"" + curExe + "\"\r\n" +
                    "(goto) 2>nul & del /f /q \"%~f0\"\r\n";

                File.WriteAllText(scriptPath, script, Encoding.ASCII);

                var psi = new ProcessStartInfo("cmd.exe", "/c \"" + scriptPath + "\"")
                {
                    UseShellExecute = true,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);

                if (log != null) log("[OK] Update staged. Restarting...");
                return true;
            }
            catch (Exception ex)
            {
                if (log != null) log("[ERR] Update failed: " + ex.Message);
                return false;
            }
        }
    }
}
