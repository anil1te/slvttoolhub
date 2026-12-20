using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading.Tasks;
using SlvtToolHub.Models;

namespace SlvtToolHub.Services
{
    public class InstallerService
    {
        public event Action<string> Log;

        private void Emit(string msg)
        {
            var h = Log;
            if (h != null) h(msg);
        }

        public bool IsWingetAvailable()
        {
            try
            {
                var psi = new ProcessStartInfo("winget.exe", "--version")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(4000);
                    return p.ExitCode == 0;
                }
            }
            catch { return false; }
        }

        public async Task<bool> InstallAppAsync(AppEntry app)
        {
            if (string.Equals(app.type, "oneshot", StringComparison.OrdinalIgnoreCase))
                return await RunOneShotAsync(app).ConfigureAwait(false);
            if (string.Equals(app.type, "direct", StringComparison.OrdinalIgnoreCase))
                return await InstallDirectAsync(app).ConfigureAwait(false);
            return await InstallWingetAsync(app).ConfigureAwait(false);
        }

        private async Task<bool> RunOneShotAsync(AppEntry app)
        {
            if (string.IsNullOrWhiteSpace(app.url))
            {
                Emit("[ERR] Missing URL for oneshot tool " + app.name);
                return false;
            }

            string safeId = string.IsNullOrWhiteSpace(app.id) ? "tool" : app.id;
            string sandbox = Path.Combine(
                Path.GetTempPath(),
                "SLVTOS_OneShot",
                safeId + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(sandbox);

            try
            {
                bool isZip = string.Equals(app.archiveType, "zip", StringComparison.OrdinalIgnoreCase);
                string urlExt = Path.GetExtension(new Uri(app.url).AbsolutePath);
                string ext = isZip ? ".zip" : (string.IsNullOrEmpty(urlExt) ? ".exe" : urlExt);
                string downloaded = Path.Combine(sandbox, safeId + ext);

                Emit("[GET] Downloading oneshot " + app.name + " -> " + downloaded);
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("SLVTOS-ToolHub/1.0");
                    byte[] data = await http.GetByteArrayAsync(new Uri(app.url)).ConfigureAwait(false);
                    File.WriteAllBytes(downloaded, data);
                }

                string target = downloaded;
                if (isZip)
                {
                    string unpacked = Path.Combine(sandbox, "unpacked");
                    Directory.CreateDirectory(unpacked);
                    Emit("[ZIP] Unpacking " + app.name + " -> " + unpacked);
                    ZipFile.ExtractToDirectory(downloaded, unpacked);

                    if (!string.IsNullOrWhiteSpace(app.entryExe))
                    {
                        string directCandidate = Path.Combine(unpacked, app.entryExe);
                        if (File.Exists(directCandidate))
                        {
                            target = directCandidate;
                        }
                        else
                        {
                            string fileName = Path.GetFileName(app.entryExe);
                            string[] matches = Directory.GetFiles(unpacked, fileName, SearchOption.AllDirectories);
                            if (matches.Length == 0)
                            {
                                Emit("[ERR] entryExe not found in archive: " + app.entryExe);
                                return false;
                            }
                            target = matches[0];
                        }
                    }
                    else
                    {
                        string[] exes = Directory.GetFiles(unpacked, "*.exe", SearchOption.AllDirectories);
                        if (exes.Length == 0)
                        {
                            Emit("[ERR] No .exe found in archive for " + app.name);
                            return false;
                        }
                        target = exes[0];
                    }
                }

                string targetExt = (Path.GetExtension(target) ?? "").ToLowerInvariant();
                string extraArgs = app.args ?? "";
                ProcessStartInfo psi;

                if (targetExt == ".ps1")
                {
                    psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + target + "\" " + extraArgs);
                }
                else if (targetExt == ".cmd" || targetExt == ".bat")
                {
                    psi = new ProcessStartInfo("cmd.exe", "/c \"\"" + target + "\" " + extraArgs + "\"");
                }
                else
                {
                    psi = new ProcessStartInfo(target, extraArgs);
                }

                psi.UseShellExecute = true;
                psi.WorkingDirectory = Path.GetDirectoryName(target);
                if (app.runAsAdmin) psi.Verb = "runas";

                Emit("[RUN] Running " + app.name + " (waiting for exit)...");
                using (var proc = Process.Start(psi))
                {
                    if (proc == null)
                    {
                        Emit("[ERR] Failed to start process for " + app.name);
                        return false;
                    }
                    await proc.WaitForExitAsync().ConfigureAwait(false);
                    return proc.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                Emit("[ERR] Oneshot " + app.name + ": " + ex.Message);
                return false;
            }
            finally
            {
                bool cleaned = false;
                for (int attempt = 1; attempt <= 5; attempt++)
                {
                    try
                    {
                        if (!Directory.Exists(sandbox)) { cleaned = true; break; }
                        Directory.Delete(sandbox, true);
                        cleaned = true;
                        break;
                    }
                    catch
                    {
                        if (attempt < 5) await Task.Delay(400).ConfigureAwait(false);
                    }
                }
                if (cleaned) Emit("[OK] Cleaned temp files for " + app.name);
                else Emit("[!] Could not remove locked temp folder: " + sandbox);
            }
        }

        private async Task<bool> InstallWingetAsync(AppEntry app)
        {
            if (string.IsNullOrWhiteSpace(app.wingetId))
            {
                Emit("[ERR] Missing wingetId for " + app.name);
                return false;
            }
            Emit("[WGT] Installing " + app.name + " (" + app.wingetId + ")...");
            string args = string.Format("install --id \"{0}\" --exact --silent --accept-package-agreements --accept-source-agreements --disable-interactivity", app.wingetId);
            return await RunProcessAsync("winget.exe", args).ConfigureAwait(false);
        }

        private async Task<bool> InstallDirectAsync(AppEntry app)
        {
            if (string.IsNullOrWhiteSpace(app.url))
            {
                Emit("[ERR] Missing URL for " + app.name);
                return false;
            }
            try
            {
                string tempDir = Path.Combine(Path.GetTempPath(), "SLVTOS_Downloads");
                Directory.CreateDirectory(tempDir);
                string ext = string.Equals(app.archiveType, "zip", StringComparison.OrdinalIgnoreCase) ? ".zip" : Path.GetExtension(new Uri(app.url).AbsolutePath);
                if (string.IsNullOrEmpty(ext)) ext = ".exe";
                string target = Path.Combine(tempDir, app.id + ext);

                Emit("[GET] Downloading " + app.name + " -> " + target);
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("SLVTOS-ToolHub/1.0");
                    byte[] data = await http.GetByteArrayAsync(new Uri(app.url)).ConfigureAwait(false);
                    File.WriteAllBytes(target, data);
                }

                if (string.Equals(app.archiveType, "zip", StringComparison.OrdinalIgnoreCase))
                {
                    string dest = Path.Combine(@"C:\Tools", app.id);
                    Directory.CreateDirectory(dest);
                    Emit("[ZIP] Extracting " + app.name + " -> " + dest);
                    ZipFile.ExtractToDirectory(target, dest);
                    return true;
                }

                string args = app.silentArgs ?? "";
                if (ext.Equals(".msi", StringComparison.OrdinalIgnoreCase))
                {
                    return await RunProcessAsync("msiexec.exe", "/i \"" + target + "\" /qn /norestart " + args).ConfigureAwait(false);
                }
                return await RunProcessAsync(target, args).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Emit("[ERR] " + app.name + ": " + ex.Message);
                return false;
            }
        }

        public Task<bool> RunProcessAsync(string fileName, string arguments)
        {
            return Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo(fileName, arguments)
                    {
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    };
                    using (var proc = new Process { StartInfo = psi })
                    {
                        proc.OutputDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Emit("  " + e.Data.Trim()); };
                        proc.ErrorDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Emit("  ! " + e.Data.Trim()); };
                        proc.Start();
                        proc.BeginOutputReadLine();
                        proc.BeginErrorReadLine();
                        proc.WaitForExit();
                        return proc.ExitCode == 0;
                    }
                }
                catch (Exception ex)
                {
                    Emit("[ERR] Failed to run " + fileName + ": " + ex.Message);
                    return false;
                }
            });
        }
    }
}
