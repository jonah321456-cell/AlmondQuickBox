using System;
using System.Collections.Generic;
using System.IO;

namespace AlmondQuickBox
{
    public static class DesktopImporter
    {
        private static readonly string[] DevAiKeywords = new string[]
        {
            "visual studio", "vs code", "vscode", "pycharm", "intellij", "idea", "dev-c++", "dev c++",
            "matlab", "typora", "sql server", "vmware", "apifox", "sas", "blender", "antigravity",
            "chatgpt", "gemini", "deepseek", "豆包", "claude", "cursor", "git", "python", "anaconda",
            "docker", "postman", "navicat", "datagrip", "clion", "webstorm", "android studio", "xcpc", "codeblocks"
        };

        private static readonly string[] EntertainmentKeywords = new string[]
        {
            "steam", "ea", "nba", "rockstar", "epic", "wegame", "雷神", "uu加速", "网易云", "qq音乐",
            "spotify", "哔哩哔哩", "bilibili", "爱奇艺", "腾讯视频", "优酷", "potplayer", "vlc",
            "微信", "wechat", "qq", "tim", "discord", "wallpaper engine", "legion", "游戏"
        };

        private static readonly string[] StudyWorkKeywords = new string[]
        {
            "wps", "word", "excel", "powerpoint", "office", "chrome", "edge", "firefox", "浏览器",
            "知云", "zotero", "endnote", "notion", "obsidian", "onenote", "网易邮箱", "outlook",
            "钉钉", "腾讯会议", "飞书", "zoom", "百度网盘", "夸克网盘", "阿里云盘", "onedrive",
            "考试", "录屏", "clash", "v2ray", "x-rite", "adobe", "photoshop", "pdf", "acrobat", "everything"
        };

        /// <summary>
        /// Imports shortcuts and folders from User Desktop + Public Desktop into categories.
        /// Never moves or deletes any real files on disk.
        /// Returns number of newly added items.
        /// </summary>
        public static int ImportFromDesktop(AppConfig config)
        {
            HashSet<string> existingPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> existingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (CategoryModel cat in config.Categories)
            {
                foreach (ShortcutItem item in cat.Items)
                {
                    if (!string.IsNullOrWhiteSpace(item.Path)) existingPaths.Add(item.Path);
                    if (!string.IsNullOrWhiteSpace(item.Name)) existingNames.Add(item.Name);
                }
            }

            List<string> roots = new List<string>();
            string userDesktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string publicDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
            if (!string.IsNullOrWhiteSpace(userDesktop) && Directory.Exists(userDesktop)) roots.Add(userDesktop);
            if (!string.IsNullOrWhiteSpace(publicDesktop) && Directory.Exists(publicDesktop)
                && !string.Equals(userDesktop, publicDesktop, StringComparison.OrdinalIgnoreCase))
            {
                roots.Add(publicDesktop);
            }

            int addedCount = 0;

            foreach (string root in roots)
            {
                // 1. Folders first
                try
                {
                    string[] dirs = Directory.GetDirectories(root);
                    foreach (string dir in dirs)
                    {
                        DirectoryInfo di = new DirectoryInfo(dir);
                        if ((di.Attributes & FileAttributes.Hidden) != 0 || (di.Attributes & FileAttributes.System) != 0)
                            continue;
                        if (existingPaths.Contains(dir)) continue;

                        CategoryModel targetCat = FindOrCreateCategory(config, "常用文件夹");
                        targetCat.Items.Add(new ShortcutItem
                        {
                            Name = di.Name,
                            Path = dir,
                            IsFolder = true
                        });
                        existingPaths.Add(dir);
                        existingNames.Add(di.Name);
                        addedCount++;
                    }
                }
                catch { }

                // 2. Files and shortcuts (.lnk, .url, etc.)
                try
                {
                    string[] files = Directory.GetFiles(root);
                    foreach (string file in files)
                    {
                        FileInfo fi = new FileInfo(file);
                        if ((fi.Attributes & FileAttributes.Hidden) != 0 || (fi.Attributes & FileAttributes.System) != 0)
                            continue;
                        if (string.Equals(fi.Name, "desktop.ini", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (existingPaths.Contains(file)) continue;

                        string displayName = GetCleanDisplayName(file, false);
                        if (existingNames.Contains(displayName))
                        {
                            // Skip duplicate shortcut existing on both User & Public Desktop
                            continue;
                        }

                        string catName = GuessCategoryName(displayName);
                        CategoryModel targetCat = FindOrCreateCategory(config, catName);
                        targetCat.Items.Add(new ShortcutItem
                        {
                            Name = displayName,
                            Path = file,
                            IsFolder = false
                        });
                        existingPaths.Add(file);
                        existingNames.Add(displayName);
                        addedCount++;
                    }
                }
                catch { }
            }

            config.HasImportedDesktop = true;
            return addedCount;
        }

        public static string GetCleanDisplayName(string path, bool isFolder)
        {
            if (isFolder)
            {
                return new DirectoryInfo(path).Name;
            }
            string ext = Path.GetExtension(path);
            if (string.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".url", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetFileNameWithoutExtension(path);
            }
            return Path.GetFileName(path);
        }

        private static string GuessCategoryName(string displayName)
        {
            string lower = displayName.ToLowerInvariant();
            foreach (string kw in DevAiKeywords)
            {
                if (lower.Contains(kw)) return "开发与 AI";
            }
            foreach (string kw in EntertainmentKeywords)
            {
                if (lower.Contains(kw)) return "社交与娱乐";
            }
            foreach (string kw in StudyWorkKeywords)
            {
                if (lower.Contains(kw)) return "学习与办公";
            }
            return "学习与办公";
        }

        private static CategoryModel FindOrCreateCategory(AppConfig config, string name)
        {
            foreach (CategoryModel cat in config.Categories)
            {
                if (string.Equals(cat.Name, name, StringComparison.OrdinalIgnoreCase))
                    return cat;
            }
            CategoryModel created = new CategoryModel(name);
            config.Categories.Add(created);
            return created;
        }
    }
}
