using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

namespace AlmondQuickBox
{
    public static class Program
    {
        private static Mutex _singleInstanceMutex;
        private static Forms.NotifyIcon _trayIcon;
        private static QuickBoxWindow _mainWindow;

        [STAThread]
        public static void Main(string[] args)
        {
            // Headless self-test mode for verification without opening GUI
            if (args != null && args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                RunSelfTest();
                return;
            }

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "AlmondQuickBox_SingleInstance_Mutex_V1", out createdNew);
            if (!createdNew)
            {
                MessageBox.Show("杏花收纳盒已在后台运行！\n点击屏幕右侧边缘的小拉手，或按 Alt + Q 即可呼出抽屉。",
                    "杏花收纳盒", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                AppConfig config = ConfigStore.Load();
                _mainWindow = new QuickBoxWindow(config);

                SetupTrayIcon(app, config, _mainWindow);

                app.Exit += delegate
                {
                    if (_trayIcon != null)
                    {
                        _trayIcon.Visible = false;
                        _trayIcon.Dispose();
                    }
                };

                _mainWindow.InitializeAndShow();
                app.Run();
            }
            finally
            {
                if (_singleInstanceMutex != null)
                {
                    try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                    _singleInstanceMutex.Dispose();
                }
            }
        }

        private static void SetupTrayIcon(Application app, AppConfig config, QuickBoxWindow window)
        {
            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.Icon = CreateAlmondTrayIcon();
            _trayIcon.Text = "杏花收纳盒 (Alt+Q 呼出)";
            _trayIcon.Visible = true;

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();

            Forms.ToolStripMenuItem toggleItem = new Forms.ToolStripMenuItem("展开 / 收起抽屉 (Alt+Q)");
            toggleItem.Click += delegate { window.Dispatcher.Invoke(new Action(window.ToggleDrawer)); };
            menu.Items.Add(toggleItem);

            Forms.ToolStripMenuItem importItem = new Forms.ToolStripMenuItem("一键导入桌面图标");
            importItem.Click += delegate { window.Dispatcher.Invoke(new Action(delegate { window.RunDesktopImport(true); })); };
            menu.Items.Add(importItem);

            Forms.ToolStripMenuItem deskIconsItem = new Forms.ToolStripMenuItem("隐藏 / 显示桌面图标");
            deskIconsItem.Click += delegate { window.Dispatcher.Invoke(new Action(window.ToggleDesktopIconsWithRefresh)); };
            menu.Items.Add(deskIconsItem);

            menu.Items.Add(new Forms.ToolStripSeparator());

            Forms.ToolStripMenuItem autoSolarItem = new Forms.ToolStripMenuItem("日出日落自动配色");
            autoSolarItem.Click += delegate
            {
                window.Dispatcher.Invoke(new Action(delegate
                {
                    config.ThemeMode = (int)ThemeScheduleMode.SunriseSunset;
                    ConfigStore.Save(config);
                    window.EvaluateAndApplyTheme(true);
                }));
            };
            menu.Items.Add(autoSolarItem);

            Forms.ToolStripMenuItem dayItem = new Forms.ToolStripMenuItem("锁定 · 画廊暖白（白天）");
            dayItem.Click += delegate
            {
                window.Dispatcher.Invoke(new Action(delegate
                {
                    config.ThemeMode = (int)ThemeScheduleMode.AlwaysDay;
                    ConfigStore.Save(config);
                    window.EvaluateAndApplyTheme(true);
                }));
            };
            menu.Items.Add(dayItem);

            Forms.ToolStripMenuItem nightItem = new Forms.ToolStripMenuItem("锁定 · 深青釉（夜晚）");
            nightItem.Click += delegate
            {
                window.Dispatcher.Invoke(new Action(delegate
                {
                    config.ThemeMode = (int)ThemeScheduleMode.AlwaysNight;
                    ConfigStore.Save(config);
                    window.EvaluateAndApplyTheme(true);
                }));
            };
            menu.Items.Add(nightItem);

            menu.Items.Add(new Forms.ToolStripSeparator());

            Forms.ToolStripMenuItem settingsItem = new Forms.ToolStripMenuItem("设置...");
            settingsItem.Click += delegate { window.Dispatcher.Invoke(new Action(window.OpenSettingsDialog)); };
            menu.Items.Add(settingsItem);

            Forms.ToolStripMenuItem exitItem = new Forms.ToolStripMenuItem("退出杏花收纳盒");
            exitItem.Click += delegate
            {
                window.Dispatcher.Invoke(new Action(delegate
                {
                    window.Close();
                    app.Shutdown();
                }));
            };
            menu.Items.Add(exitItem);

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.MouseClick += delegate(object s, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left)
                {
                    window.Dispatcher.Invoke(new Action(window.ToggleDrawer));
                }
            };
        }

        /// <summary>
        /// Draws a crisp Van Gogh Almond Blossom inspired celadon-and-ivory icon in memory.
        /// </summary>
        private static Icon CreateAlmondTrayIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                // Celadon circle base
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(255, 62, 118, 124)))
                {
                    g.FillEllipse(bg, 2, 2, 28, 28);
                }

                // Warm ivory ring border
                using (Pen border = new Pen(Color.FromArgb(255, 244, 239, 226), 2f))
                {
                    g.DrawEllipse(border, 3, 3, 26, 26);
                }

                // Stylized 5-petal almond blossom in warm ivory
                using (SolidBrush petal = new SolidBrush(Color.FromArgb(255, 246, 241, 230)))
                {
                    float cx = 16f, cy = 16f, r = 5.4f;
                    for (int i = 0; i < 5; i++)
                    {
                        double angle = (i * 72.0 - 90.0) * Math.PI / 180.0;
                        float px = cx + (float)(Math.Cos(angle) * r);
                        float py = cy + (float)(Math.Sin(angle) * r);
                        g.FillEllipse(petal, px - 3.6f, py - 3.6f, 7.2f, 7.2f);
                    }
                }

                // Olive-gold center pistil
                using (SolidBrush center = new SolidBrush(Color.FromArgb(255, 92, 134, 112)))
                {
                    g.FillEllipse(center, 13.5f, 13.5f, 5f, 5f);
                }

                IntPtr hIcon = bmp.GetHicon();
                return Icon.FromHandle(hIcon);
            }
        }

        private static void RunSelfTest()
        {
            string logPath = System.IO.Path.Combine(ConfigStore.BaseDir, "selftest_report.txt");
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            try
            {
                DateTime dec22 = new DateTime(2026, 12, 22, 12, 0, 0);
                DateTime jun21 = new DateTime(2026, 6, 21, 12, 0, 0);

                SolarTimes bjWinter = SolarCalculator.Calculate(dec22, 39.9042, 116.4074);
                SolarTimes bjSummer = SolarCalculator.Calculate(jun21, 39.9042, 116.4074);
                SolarTimes shWinter = SolarCalculator.Calculate(dec22, 31.2304, 121.4737);

                sb.AppendLine("Beijing Dec 22: " + bjWinter.SummaryText);
                sb.AppendLine("Beijing Jun 21: " + bjSummer.SummaryText);
                sb.AppendLine("Shanghai Dec 22: " + shWinter.SummaryText);

                var folderIcon = NativeWin32.GetRealShellIcon(Environment.GetFolderPath(Environment.SpecialFolder.Windows), true);
                var exeIcon = NativeWin32.GetRealShellIcon(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe"), false);
                sb.AppendLine("Folder icon extracted: " + (folderIcon != null ? string.Format("{0}x{1}", folderIcon.Width, folderIcon.Height) : "NULL"));
                sb.AppendLine("Exe icon extracted: " + (exeIcon != null ? string.Format("{0}x{1}", exeIcon.Width, exeIcon.Height) : "NULL"));
                sb.AppendLine("Desktop icons visible check: " + NativeWin32.AreDesktopIconsVisible());

                // Full WPF UI + Acrylic + Day/Night + SettingsDialog smoke test (in-memory config, no disk changes)
                AppConfig testCfg = new AppConfig();
                testCfg.HasImportedDesktop = true;
                testCfg.Categories.Add(new CategoryModel("常用文件夹"));
                testCfg.Categories[0].Items.Add(new ShortcutItem
                {
                    Name = "Windows",
                    Path = Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    IsFolder = true
                });
                testCfg.Categories.Add(new CategoryModel("开发与 AI"));
                testCfg.Categories[1].Items.Add(new ShortcutItem
                {
                    Name = "Notepad",
                    Path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe"),
                    IsFolder = false
                });

                QuickBoxWindow win = new QuickBoxWindow(testCfg);
                win.Opacity = 0;
                win.Show();
                testCfg.ThemeMode = (int)ThemeScheduleMode.AlwaysDay;
                win.EvaluateAndApplyTheme(true);
                bool acrylicDayOk = NativeWin32.ApplyWin11Acrylic(win, false, false);
                testCfg.ThemeMode = (int)ThemeScheduleMode.AlwaysNight;
                win.EvaluateAndApplyTheme(true);
                bool acrylicNightOk = NativeWin32.ApplyWin11Acrylic(win, true, false);
                win.RebuildAll();

                SettingsDialog settings = new SettingsDialog(testCfg, ThemeManager.CreateGalleryIvory(), null, null);
                settings.Opacity = 0;
                settings.Show();
                settings.Close();

                win.Close();
                sb.AppendLine("UI QuickBoxWindow Day Acrylic: " + acrylicDayOk);
                sb.AppendLine("UI QuickBoxWindow Night Acrylic: " + acrylicNightOk);
                sb.AppendLine("UI SettingsDialog: OK");
                sb.AppendLine("SELF_TEST_OK");
            }
            catch (Exception ex)
            {
                sb.AppendLine("SELF_TEST_ERROR: " + ex.ToString());
            }

            System.IO.File.WriteAllText(logPath, sb.ToString(), new System.Text.UTF8Encoding(false));
        }
    }
}
