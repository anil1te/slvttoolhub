using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using SlvtToolHub.Models;

namespace SlvtToolHub.Services
{
    public class CatalogService
    {
        private readonly JsonSerializerOptions _jsonOpts = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };
        private readonly string _settingsPath;
        private readonly string _cachePath;

        public static string GetExeDir()
        {
            string proc = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(proc))
            {
                string dir = Path.GetDirectoryName(proc);
                if (!string.IsNullOrEmpty(dir)) return dir;
            }
            return AppContext.BaseDirectory;
        }

        public CatalogService()
        {
            string baseDir = GetExeDir();
            _settingsPath = Path.Combine(baseDir, "toolhub.config.json");
            _cachePath = Path.Combine(baseDir, "apps.cache.json");
        }

        public HubSettings LoadSettings()
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    string raw = File.ReadAllText(_settingsPath, Encoding.UTF8);
                    var cfg = JsonSerializer.Deserialize<HubSettings>(raw, _jsonOpts);
                    if (cfg != null) return cfg;
                }
            }
            catch { }
            return new HubSettings();
        }

        public void SaveSettings(HubSettings cfg)
        {
            string raw = JsonSerializer.Serialize(cfg, _jsonOpts);
            File.WriteAllText(_settingsPath, raw, Encoding.UTF8);
        }

        public string FindLocalCatalog(HubSettings cfg)
        {
            if (!string.IsNullOrWhiteSpace(cfg.localCatalogPath) && File.Exists(cfg.localCatalogPath))
                return cfg.localCatalogPath;

            string baseDir = GetExeDir();
            string[] candidates = new string[]
            {
                Path.Combine(baseDir, "apps.json"),
                Path.Combine(baseDir, "catalog", "apps.json"),
                Path.Combine(baseDir, "..", "catalog", "apps.json"),
                @"C:\SLVTOS\ToolHub\apps.json",
                @"C:\slvtos\toolhub\catalog\apps.json"
            };
            foreach (var p in candidates)
            {
                string full = Path.GetFullPath(p);
                if (File.Exists(full)) return full;
            }
            return null;
        }

        public async Task<CatalogLoadResult> LoadCatalogAsync(HubSettings cfg, bool preferRemote)
        {
            if (preferRemote && !string.IsNullOrWhiteSpace(cfg.catalogUrl) && !cfg.catalogUrl.Contains("<user>"))
            {
                try
                {
                    using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) })
                    {
                        client.DefaultRequestHeaders.UserAgent.ParseAdd("SLVTOS-ToolHub/1.0");
                        string raw = await client.GetStringAsync(cfg.catalogUrl).ConfigureAwait(false);
                        var remote = JsonSerializer.Deserialize<CatalogRoot>(raw, _jsonOpts);
                        if (remote != null && remote.apps != null && remote.apps.Length > 0)
                        {
                            try { File.WriteAllText(_cachePath, raw, Encoding.UTF8); } catch { }
                            return new CatalogLoadResult { Catalog = remote, Source = "GITHUB REMOTE (" + cfg.catalogUrl + ")" };
                        }
                    }
                }
                catch { }
            }

            if (File.Exists(_cachePath) && preferRemote)
            {
                try
                {
                    var cached = JsonSerializer.Deserialize<CatalogRoot>(File.ReadAllText(_cachePath, Encoding.UTF8), _jsonOpts);
                    if (cached != null && cached.apps != null && cached.apps.Length > 0)
                        return new CatalogLoadResult { Catalog = cached, Source = "LOCAL CACHE (" + _cachePath + ")" };
                }
                catch { }
            }

            string localPath = FindLocalCatalog(cfg);
            if (!string.IsNullOrEmpty(localPath))
            {
                var local = JsonSerializer.Deserialize<CatalogRoot>(File.ReadAllText(localPath, Encoding.UTF8), _jsonOpts);
                if (local != null && local.apps != null && local.apps.Length > 0)
                    return new CatalogLoadResult { Catalog = local, Source = "LOCAL FILE (" + localPath + ")" };
            }

            return new CatalogLoadResult { Catalog = new CatalogRoot { catalogName = "EMPTY", apps = new AppEntry[0] }, Source = "NO CATALOG FOUND" };
        }
    }

    public class CatalogLoadResult
    {
        public CatalogRoot Catalog { get; set; }
        public string Source { get; set; }
    }
}
