using System.ComponentModel;

namespace SlvtToolHub.Models
{
    public class CatalogRoot
    {
        public int schemaVersion { get; set; }
        public string catalogName { get; set; }
        public string updatedAt { get; set; }
        public string notes { get; set; }
        public AppEntry[] apps { get; set; }
    }

    public class AppEntry : INotifyPropertyChanged
    {
        private bool _isSelected;
        private string _status = "";

        public string id { get; set; }
        public string name { get; set; }
        public string category { get; set; }
        public string type { get; set; } // "winget" or "direct"
        public string wingetId { get; set; }
        public string url { get; set; }
        public string silentArgs { get; set; }
        public string args { get; set; }
        public string entryExe { get; set; }
        public bool runAsAdmin { get; set; }
        public string archiveType { get; set; } // "zip" or ""
        public string description { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set { _isSelected = value; OnPropertyChanged("IsSelected"); }
        }

        public string Status
        {
            get { return _status; }
            set
            {
                _status = value;
                OnPropertyChanged("Status");
                OnPropertyChanged("StatusColor");
            }
        }

        public string StatusColor
        {
            get
            {
                if (_status == "[OK]") return "#4ADE80";
                if (_status == "[FAIL]") return "#F87171";
                if (_status == "INSTALLING..." || _status == "RUNNING...") return "#FFFFFF";
                return "#9A9A9A";
            }
        }

        public string SourceBadge
        {
            get
            {
                if (string.Equals(type, "oneshot", System.StringComparison.OrdinalIgnoreCase)) return "[RUN]";
                if (string.Equals(type, "direct", System.StringComparison.OrdinalIgnoreCase)) return "[URL]";
                return "[WGT]";
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string prop)
        {
            var h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(prop));
        }
    }

    public class HubSettings
    {
        public string catalogUrl { get; set; } = "https://raw.githubusercontent.com/anil1te/slvttoolhub/main/apps.json";
        public string localCatalogPath { get; set; } = "";
        public string githubRepo { get; set; } = "anil1te/slvttoolhub";
    }
}
