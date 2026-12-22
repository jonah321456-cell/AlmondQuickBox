using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AlmondQuickBox
{
    public enum ThemeScheduleMode
    {
        SunriseSunset = 0,
        FixedTime = 1,
        AlwaysDay = 2,
        AlwaysNight = 3
    }

    public class ShortcutItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Path { get; set; }
        public bool IsFolder { get; set; }

        public ShortcutItem()
        {
            Id = Guid.NewGuid().ToString("N");
        }
    }

    public class CategoryModel
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public List<ShortcutItem> Items { get; set; }

        public CategoryModel()
        {
            Id = Guid.NewGuid().ToString("N");
            Items = new List<ShortcutItem>();
        }

        public CategoryModel(string name) : this()
        {
            Name = name;
        }
    }

    public class CityPreset
    {
        public string Name { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }

        public CityPreset(string name, double lat, double lon)
        {
            Name = name;
            Latitude = lat;
            Longitude = lon;
        }

        public override string ToString()
        {
            return Name;
        }
    }

    public class AppConfig
    {
        public int ThemeMode { get; set; } // ThemeScheduleMode
        public string CityName { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public string FixedDayStart { get; set; }
        public string FixedNightStart { get; set; }
        public bool SingleClickLaunch { get; set; }
        public bool AutoCollapseOnDeactivate { get; set; }
        public bool PullTabTopmost { get; set; }
        public bool SyncWindowsTaskbarTheme { get; set; }
        public bool StartWithWindows { get; set; }
        public int DrawerWidth { get; set; }
        public bool HasImportedDesktop { get; set; }
        public List<CategoryModel> Categories { get; set; }

        public AppConfig()
        {
            ThemeMode = (int)ThemeScheduleMode.SunriseSunset;
            CityName = "北京";
            Latitude = 39.9042;
            Longitude = 116.4074;
            FixedDayStart = "07:00";
            FixedNightStart = "19:00";
            SingleClickLaunch = true;
            AutoCollapseOnDeactivate = true;
            PullTabTopmost = true;
            SyncWindowsTaskbarTheme = false;
            StartWithWindows = false;
            DrawerWidth = 408;
            HasImportedDesktop = false;
            Categories = new List<CategoryModel>();
        }
    }

    public static class ConfigStore
    {
        public static string BaseDir
        {
            get
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                return exeDir;
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(BaseDir, "config.json"); }
        }

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = 10 * 1024 * 1024;
                    AppConfig cfg = ser.Deserialize<AppConfig>(json);
                    if (cfg != null)
                    {
                        EnsureDefaults(cfg);
                        return cfg;
                    }
                }
            }
            catch
            {
                // Fall back to fresh default config if corrupted
            }

            AppConfig fresh = new AppConfig();
            EnsureDefaults(fresh);
            return fresh;
        }

        public static void Save(AppConfig config)
        {
            try
            {
                EnsureDefaults(config);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 10 * 1024 * 1024;
                string raw = ser.Serialize(config);
                string pretty = FormatJson(raw);
                File.WriteAllText(ConfigPath, pretty, new UTF8Encoding(false));
            }
            catch
            {
                // Ignore transient write errors
            }
        }

        private static void EnsureDefaults(AppConfig cfg)
        {
            if (string.IsNullOrWhiteSpace(cfg.CityName)) cfg.CityName = "北京";
            if (string.IsNullOrWhiteSpace(cfg.FixedDayStart)) cfg.FixedDayStart = "07:00";
            if (string.IsNullOrWhiteSpace(cfg.FixedNightStart)) cfg.FixedNightStart = "19:00";
            if (cfg.DrawerWidth < 340 || cfg.DrawerWidth > 620) cfg.DrawerWidth = 408;
            if (cfg.Categories == null) cfg.Categories = new List<CategoryModel>();
            if (cfg.Categories.Count == 0)
            {
                cfg.Categories.Add(new CategoryModel("常用文件夹"));
                cfg.Categories.Add(new CategoryModel("开发与 AI"));
                cfg.Categories.Add(new CategoryModel("学习与办公"));
                cfg.Categories.Add(new CategoryModel("社交与娱乐"));
            }
            foreach (CategoryModel cat in cfg.Categories)
            {
                if (string.IsNullOrWhiteSpace(cat.Id)) cat.Id = Guid.NewGuid().ToString("N");
                if (cat.Items == null) cat.Items = new List<ShortcutItem>();
                foreach (ShortcutItem item in cat.Items)
                {
                    if (string.IsNullOrWhiteSpace(item.Id)) item.Id = Guid.NewGuid().ToString("N");
                }
            }
        }

        private static string FormatJson(string json)
        {
            StringBuilder sb = new StringBuilder();
            bool inString = false;
            bool escaped = false;
            int indent = 0;

            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (inString)
                {
                    sb.Append(c);
                    if (escaped)
                    {
                        escaped = false;
                    }
                    else if (c == '\\')
                    {
                        escaped = true;
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                    sb.Append(c);
                }
                else if (c == '{' || c == '[')
                {
                    sb.Append(c);
                    sb.AppendLine();
                    indent++;
                    sb.Append(new string(' ', indent * 2));
                }
                else if (c == '}' || c == ']')
                {
                    sb.AppendLine();
                    indent = Math.Max(0, indent - 1);
                    sb.Append(new string(' ', indent * 2));
                    sb.Append(c);
                }
                else if (c == ',')
                {
                    sb.Append(c);
                    sb.AppendLine();
                    sb.Append(new string(' ', indent * 2));
                }
                else if (c == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(c))
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }
}
