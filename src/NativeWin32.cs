using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace AlmondQuickBox
{
    public static class NativeWin32
    {
        // ============================================================
        // 1. DWM Windows 11 Acrylic Backdrop & Rounded Corners
        // ============================================================
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

        private const int DWMWCP_ROUND = 2;
        private const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS
        {
            public int cxLeftWidth;
            public int cxRightWidth;
            public int cyTopHeight;
            public int cyBottomHeight;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

        private enum AccentState
        {
            ACCENT_DISABLED = 0,
            ACCENT_ENABLE_BLURBEHIND = 3,
            ACCENT_ENABLE_ACRYLICBLURBEHIND = 4
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public AccentState AccentState;
            public int AccentFlags;
            public uint GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        private const int WCA_ACCENT_POLICY = 19;

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        public static void HideFromAltTab(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW);
        }

        /// <summary>
        /// Applies genuine Windows 11 rounded corners + native Acrylic backdrop blur.
        /// </summary>
        public static bool ApplyWin11Acrylic(Window window, bool isDark, bool isPillWindow)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return false;

            try
            {
                HwndSource source = HwndSource.FromHwnd(hwnd);
                if (source != null && source.CompositionTarget != null)
                {
                    source.CompositionTarget.BackgroundColor = Colors.Transparent;
                }

                MARGINS margins = new MARGINS
                {
                    cxLeftWidth = -1,
                    cxRightWidth = -1,
                    cyTopHeight = -1,
                    cyBottomHeight = -1
                };
                DwmExtendFrameIntoClientArea(hwnd, ref margins);

                int darkMode = isDark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

                int corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

                // Subtle tailored DWM border tint (COLORREF 0x00BBGGRR)
                int borderColor = isDark ? 0x005A6660 : 0x00E4EFEF;
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));

                int backdrop = DWMSBT_TRANSIENTWINDOW;
                int hr = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
                if (hr == 0)
                {
                    return true;
                }

                // Fallback for older Windows 10/11 builds
                AccentPolicy accent = new AccentPolicy();
                accent.AccentState = AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND;
                accent.AccentFlags = 2;
                // AABBGGRR
                accent.GradientColor = isDark ? 0xB8423A1C : 0xC8E6F0F6;
                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    WindowCompositionAttributeData data = new WindowCompositionAttributeData
                    {
                        Attribute = WCA_ACCENT_POLICY,
                        SizeOfData = size,
                        Data = ptr
                    };
                    SetWindowCompositionAttribute(hwnd, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        // ============================================================
        // 2. Native High-Res Authentic Windows Icon Extraction
        // ============================================================
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_LARGEICON = 0x000000000;
        private const uint SHGFI_SYSICONINDEX = 0x000004000;
        private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
        private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;

        private const int SHIL_EXTRALARGE = 2; // 48x48 crisp icon
        private const int ILD_TRANSPARENT = 0x00000001;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [DllImport("shell32.dll", EntryPoint = "#727")]
        private static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList ppv);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [ComImport]
        [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IImageList
        {
            [PreserveSig] int Add(IntPtr hbmImage, IntPtr hbmMask, ref int pi);
            [PreserveSig] int ReplaceIcon(int i, IntPtr hicon, ref int pi);
            [PreserveSig] int SetOverlayImage(int iImage, int iOverlay);
            [PreserveSig] int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
            [PreserveSig] int AddMasked(IntPtr hbmImage, int crMask, ref int pi);
            [PreserveSig] int Draw(IntPtr pimldp);
            [PreserveSig] int Remove(int i);
            [PreserveSig] int GetIcon(int i, int flags, out IntPtr picon);
        }

        private static readonly Dictionary<string, ImageSource> IconCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        public static void ClearIconCache()
        {
            IconCache.Clear();
        }

        /// <summary>
        /// Extracts the exact, authentic full-color 48x48 Windows Shell icon for any file, shortcut (.lnk/.url), or folder.
        /// </summary>
        public static ImageSource GetRealShellIcon(string path, bool isFolder)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            string cacheKey = (isFolder ? "DIR:" : "FILE:") + path;
            ImageSource cached;
            if (IconCache.TryGetValue(cacheKey, out cached))
                return cached;

            IntPtr hIcon = IntPtr.Zero;
            try
            {
                bool exists = isFolder ? Directory.Exists(path) : File.Exists(path);
                SHFILEINFO shinfo = new SHFILEINFO();
                uint flags = SHGFI_SYSICONINDEX;
                uint attrs = 0;

                if (!exists)
                {
                    flags |= SHGFI_USEFILEATTRIBUTES;
                    attrs = isFolder ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
                }

                IntPtr res = SHGetFileInfo(path, attrs, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);
                if (res != IntPtr.Zero)
                {
                    Guid iidImageList = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
                    IImageList iml;
                    if (SHGetImageList(SHIL_EXTRALARGE, ref iidImageList, out iml) == 0 && iml != null)
                    {
                        iml.GetIcon(shinfo.iIcon, ILD_TRANSPARENT, out hIcon);
                        Marshal.ReleaseComObject(iml);
                    }
                }

                if (hIcon == IntPtr.Zero)
                {
                    SHFILEINFO fallback = new SHFILEINFO();
                    uint fbFlags = SHGFI_ICON | SHGFI_LARGEICON;
                    if (!exists) fbFlags |= SHGFI_USEFILEATTRIBUTES;
                    SHGetFileInfo(path, attrs, ref fallback, (uint)Marshal.SizeOf(fallback), fbFlags);
                    hIcon = fallback.hIcon;
                }

                if (hIcon != IntPtr.Zero)
                {
                    BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                        hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    bmp.Freeze();
                    IconCache[cacheKey] = bmp;
                    return bmp;
                }
            }
            catch
            {
                // Return null gracefully
            }
            finally
            {
                if (hIcon != IntPtr.Zero)
                {
                    DestroyIcon(hIcon);
                }
            }
            return null;
        }

        // ============================================================
        // 3. Desktop Icons Visibility Toggle (Wallpaper Engine Safe!)
        // ============================================================
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        private const uint WM_COMMAND = 0x0111;
        private const int TOGGLE_DESKTOP_ICONS_CMD = 0x7402;

        private static IntPtr FindShellDefView()
        {
            IntPtr progman = FindWindow("Progman", null);
            IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero) return defView;

            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr topHandle, IntPtr lParam)
            {
                IntPtr child = FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (child != IntPtr.Zero)
                {
                    found = child;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        public static bool AreDesktopIconsVisible()
        {
            try
            {
                IntPtr defView = FindShellDefView();
                if (defView == IntPtr.Zero) return true;
                IntPtr listView = FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
                if (listView == IntPtr.Zero) return true;
                return IsWindowVisible(listView);
            }
            catch
            {
                return true;
            }
        }

        public static bool ToggleDesktopIcons()
        {
            try
            {
                IntPtr defView = FindShellDefView();
                if (defView != IntPtr.Zero)
                {
                    SendMessage(defView, WM_COMMAND, new IntPtr(TOGGLE_DESKTOP_ICONS_CMD), IntPtr.Zero);
                    return true;
                }
            }
            catch { }
            return false;
        }

        // ============================================================
        // 4. Windows 11 Taskbar Light/Dark Sync (Opt-in!)
        // ============================================================
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam,
            uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);
        private const uint WM_SETTINGCHANGE = 0x001A;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        public static void SetWindowsTaskbarLightMode(bool lightMode)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", true))
                {
                    if (key != null)
                    {
                        int desired = lightMode ? 1 : 0;
                        object current = key.GetValue("SystemUsesLightTheme");
                        if (current == null || Convert.ToInt32(current) != desired)
                        {
                            key.SetValue("SystemUsesLightTheme", desired, RegistryValueKind.DWord);
                            UIntPtr result;
                            SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, UIntPtr.Zero,
                                "ImmersiveColorSet", SMTO_ABORTIFHUNG, 1000, out result);
                        }
                    }
                }
            }
            catch { }
        }

        // ============================================================
        // 5. Global Hotkey (Alt + Q) & Startup With Windows
        // ============================================================
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_NOREPEAT = 0x4000;
        public const uint VK_Q = 0x51;
        public const int WM_HOTKEY = 0x0312;

        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "AlmondQuickBox";

        public static void SetStartupWithWindows(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegKey, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = Process.GetCurrentProcess().MainModule.FileName;
                        key.SetValue(StartupValueName, "\"" + exePath + "\"", RegistryValueKind.String);
                    }
                    else
                    {
                        if (key.GetValue(StartupValueName) != null)
                            key.DeleteValue(StartupValueName, false);
                    }
                }
            }
            catch { }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegKey, false))
                {
                    if (key == null) return false;
                    return key.GetValue(StartupValueName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        // ============================================================
        // 6. Safe Shell Launch & File Explorer Helpers
        // ============================================================
        public static void LaunchItem(string path, bool runAsAdmin)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = path;
                psi.UseShellExecute = true;
                if (runAsAdmin)
                {
                    psi.Verb = "runas";
                }
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法打开该项：\n" + path + "\n\n" + ex.Message,
                    "杏花收纳盒", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        public static void OpenContainingFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                if (Directory.Exists(path) || File.Exists(path))
                {
                    Process.Start("explorer.exe", "/select,\"" + path + "\"");
                }
            }
            catch { }
        }
    }
}
