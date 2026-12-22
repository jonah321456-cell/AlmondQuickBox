using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;

namespace AlmondQuickBox
{
    /// <summary>
    /// Sleek right-edge frosted pull-tab (`‹` / `›`). Click or drag files onto it to reveal Quick Box.
    /// </summary>
    public class PullTabWindow : Window
    {
        private readonly Border _pill;
        private readonly TextBlock _chevron;
        private AlmondPalette _palette;
        private bool _isOpen;

        public event Action Clicked;
        public event Action DragEntered;

        public PullTabWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 24;
            Height = 68;
            Topmost = true;
            AllowDrop = true;
            Cursor = Cursors.Hand;
            Opacity = 0.78;

            _chevron = new TextBlock
            {
                Text = "‹",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(1, -2, 0, 0)
            };

            _pill = new Border
            {
                CornerRadius = new CornerRadius(11, 0, 0, 11),
                BorderThickness = new Thickness(1, 1, 0, 1),
                Child = _chevron
            };
            Content = _pill;

            MouseEnter += delegate
            {
                Opacity = 1.0;
                if (_palette != null) _pill.Background = _palette.PullTabHoverBg;
            };
            MouseLeave += delegate
            {
                Opacity = _isOpen ? 0.96 : 0.76;
                if (_palette != null) _pill.Background = _palette.PullTabBg;
            };
            MouseLeftButtonUp += delegate
            {
                if (Clicked != null) Clicked();
            };
            DragEnter += delegate
            {
                if (!_isOpen && DragEntered != null) DragEntered();
            };
            SourceInitialized += delegate
            {
                NativeWin32.HideFromAltTab(this);
            };
        }

        public void ApplyTheme(AlmondPalette palette)
        {
            _palette = palette;
            _pill.Background = palette.PullTabBg;
            _pill.BorderBrush = palette.PullTabBorder;
            _chevron.Foreground = palette.TextPrimary;
        }

        public void SetDrawerState(bool isOpen, double drawerLeft, Rect workArea)
        {
            _isOpen = isOpen;
            _chevron.Text = isOpen ? "›" : "‹";
            _pill.CornerRadius = isOpen
                ? new CornerRadius(11, 0, 0, 11)
                : new CornerRadius(11, 0, 0, 11);
            Top = workArea.Top + (workArea.Height - Height) / 2.0;
            Left = isOpen ? (drawerLeft - Width + 1) : (workArea.Right - Width);
            Opacity = isOpen ? 0.96 : 0.76;
        }
    }

    /// <summary>
    /// Main right-side collapsible Gallery Ivory / Deep Celadon Acrylic Quick Box drawer.
    /// </summary>
    public class QuickBoxWindow : Window
    {
        private const int HotkeyId = 0x5142;

        private readonly AppConfig _config;
        private readonly PullTabWindow _pullTab;
        private readonly DispatcherTimer _scheduleTimer;

        private AlmondPalette _palette;
        private bool _isDayTheme = true;
        private bool _isOpen = false;
        private bool _isAnimating = false;
        private bool _suppressAutoCollapse = false;

        private string _selectedCategoryId = null; // null == All
        private string _searchQuery = "";
        private string _scheduleSummary = "";

        // Drag-and-drop internal tracking
        private Point _dragStartPoint;
        private ShortcutItem _draggedItem;
        private CategoryModel _draggedFromCategory;

        // UI Elements
        private Border _rootBorder;
        private TextBlock _titleText;
        private TextBlock _scheduleText;
        private Border _themePillBtn;
        private TextBlock _themePillText;
        private Border _addBtn;
        private Border _settingsBtn;
        private WrapPanel _categoryTabsPanel;
        private Border _searchBorder;
        private TextBox _searchBox;
        private TextBlock _searchPlaceholder;
        private TextBlock _searchClearBtn;
        private ScrollViewer _scrollViewer;
        private StackPanel _sectionsHost;
        private Border _footerBorder;
        private Border _desktopToggleBtn;
        private TextBlock _desktopToggleText;
        private TextBlock _footerHintText;
        private Border _collapseFooterBtn;

        public QuickBoxWindow(AppConfig config)
        {
            _config = config;
            _pullTab = new PullTabWindow();
            _pullTab.Clicked += ToggleDrawer;
            _pullTab.DragEntered += delegate { if (!_isOpen) OpenDrawer(false); };

            Title = "Almond Quick Box";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Brushes.Transparent;
            Topmost = true;
            AllowDrop = true;
            FontFamily = ThemeManager.UiFont;

            // Frameless glass chrome for native Windows 11 Acrylic + rounded corners
            WindowChrome chrome = new WindowChrome
            {
                CaptionHeight = 0,
                GlassFrameThickness = new Thickness(-1),
                CornerRadius = new CornerRadius(0),
                ResizeBorderThickness = new Thickness(0)
            };
            WindowChrome.SetWindowChrome(this, chrome);

            BuildLayout();

            SourceInitialized += OnSourceInitialized;
            Deactivated += OnWindowDeactivated;
            KeyDown += OnWindowKeyDown;
            PreviewDragOver += OnWindowDragOver;
            Drop += OnWindowDrop;

            // Refresh theme schedule every 60 seconds (catches exact sunrise/sunset minute)
            _scheduleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            _scheduleTimer.Tick += delegate { EvaluateAndApplyTheme(false); };
            _scheduleTimer.Start();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            NativeWin32.HideFromAltTab(this);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            HwndSource src = HwndSource.FromHwnd(hwnd);
            if (src != null)
            {
                src.AddHook(WndProc);
            }
            NativeWin32.RegisterHotKey(hwnd, HotkeyId, NativeWin32.MOD_ALT | NativeWin32.MOD_NOREPEAT, NativeWin32.VK_Q);
            ApplyWindowGeometry(false);
            EvaluateAndApplyTheme(true);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeWin32.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
            {
                ToggleDrawer();
                handled = true;
            }
            return IntPtr.Zero;
        }

        protected override void OnClosed(EventArgs e)
        {
            try
            {
                _scheduleTimer.Stop();
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                    NativeWin32.UnregisterHotKey(hwnd, HotkeyId);
                _pullTab.Close();
            }
            catch { }
            base.OnClosed(e);
        }

        public void InitializeAndShow()
        {
            if (!_config.HasImportedDesktop && CountAllItems() == 0)
            {
                DesktopImporter.ImportFromDesktop(_config);
                ConfigStore.Save(_config);
            }

            _pullTab.Topmost = _config.PullTabTopmost;
            _pullTab.Show();

            // Show drawer open on initial launch so the user sees it immediately!
            Show();
            ApplyWindowGeometry(true);
            EvaluateAndApplyTheme(true);
            RebuildAll();
            _isOpen = true;
            SyncPullTabPosition();
            Activate();
        }

        private void BuildLayout()
        {
            _rootBorder = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8)
            };

            Grid mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Category pills
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Search bar
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Sections
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // 1. Header
            Grid header = new Grid { Margin = new Thickness(18, 16, 16, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleStack = new StackPanel();
            _titleText = new TextBlock
            {
                Text = "Quick Box",
                FontFamily = ThemeManager.SerifFont,
                FontSize = 21,
                FontWeight = FontWeights.SemiBold
            };
            _scheduleText = new TextBlock
            {
                Text = "",
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 0)
            };
            titleStack.Children.Add(_titleText);
            titleStack.Children.Add(_scheduleText);
            Grid.SetColumn(titleStack, 0);
            header.Children.Add(titleStack);

            StackPanel headerActions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 2, 0, 0)
            };

            _themePillText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            _themePillBtn = CreateHeaderPill(_themePillText, "点击切换画廊白 / 深青釉（右键恢复日出日落自动）");
            _themePillBtn.Padding = new Thickness(9, 4, 9, 4);
            _themePillBtn.Margin = new Thickness(0, 0, 6, 0);
            _themePillBtn.MouseLeftButtonUp += OnQuickToggleTheme;
            _themePillBtn.MouseRightButtonUp += delegate
            {
                _config.ThemeMode = (int)ThemeScheduleMode.SunriseSunset;
                ConfigStore.Save(_config);
                EvaluateAndApplyTheme(true);
            };
            headerActions.Children.Add(_themePillBtn);

            _addBtn = CreateHeaderIconBtn("＋", "添加分类 / 导入文件或文件夹");
            _addBtn.Margin = new Thickness(0, 0, 6, 0);
            _addBtn.MouseLeftButtonUp += OnAddMenuClicked;
            headerActions.Children.Add(_addBtn);

            _settingsBtn = CreateHeaderIconBtn("⚙", "设置（日出日落城市、交互、开机自启）");
            _settingsBtn.MouseLeftButtonUp += delegate { OpenSettingsDialog(); };
            headerActions.Children.Add(_settingsBtn);

            Grid.SetColumn(headerActions, 1);
            header.Children.Add(headerActions);
            Grid.SetRow(header, 0);
            mainGrid.Children.Add(header);

            // 2. Category Tabs Bar
            _categoryTabsPanel = new WrapPanel
            {
                Margin = new Thickness(16, 0, 16, 10)
            };
            Grid.SetRow(_categoryTabsPanel, 1);
            mainGrid.Children.Add(_categoryTabsPanel);

            // 3. Search Bar
            _searchBorder = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(16, 0, 16, 10),
                Padding = new Thickness(10, 5, 10, 5)
            };
            Grid searchGrid = new Grid();
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock searchIcon = new TextBlock
            {
                Text = "⌕",
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -1, 6, 0)
            };
            searchIcon.SetValue(FrameworkElement.TagProperty, "secondary");
            Grid.SetColumn(searchIcon, 0);
            searchGrid.Children.Add(searchIcon);

            Grid inputHolder = new Grid();
            _searchPlaceholder = new TextBlock
            {
                Text = "搜索应用或文件夹...",
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _searchBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 12.5,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _searchBox.TextChanged += delegate
            {
                _searchQuery = _searchBox.Text != null ? _searchBox.Text.Trim() : "";
                _searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchQuery) ? Visibility.Visible : Visibility.Collapsed;
                _searchClearBtn.Visibility = string.IsNullOrEmpty(_searchQuery) ? Visibility.Collapsed : Visibility.Visible;
                RebuildSections();
            };
            inputHolder.Children.Add(_searchPlaceholder);
            inputHolder.Children.Add(_searchBox);
            Grid.SetColumn(inputHolder, 1);
            searchGrid.Children.Add(inputHolder);

            _searchClearBtn = new TextBlock
            {
                Text = "✕",
                FontSize = 11,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
                Padding = new Thickness(4, 0, 2, 0)
            };
            _searchClearBtn.MouseLeftButtonUp += delegate { _searchBox.Text = ""; };
            Grid.SetColumn(_searchClearBtn, 2);
            searchGrid.Children.Add(_searchClearBtn);

            _searchBorder.Child = searchGrid;
            Grid.SetRow(_searchBorder, 2);
            mainGrid.Children.Add(_searchBorder);

            // 4. Scrollable Content Area
            _sectionsHost = new StackPanel
            {
                Margin = new Thickness(16, 2, 16, 12)
            };
            _scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _sectionsHost
            };
            ApplySlimScrollbarStyle(_scrollViewer);
            Grid.SetRow(_scrollViewer, 3);
            mainGrid.Children.Add(_scrollViewer);

            // 5. Footer
            _footerBorder = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 8, 8),
                Padding = new Thickness(14, 9, 14, 9)
            };
            Grid footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _desktopToggleText = new TextBlock { FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
            _desktopToggleBtn = CreateHeaderPill(_desktopToggleText, "一键隐藏或恢复 Windows 桌面原有图标（不删除任何文件）");
            _desktopToggleBtn.Padding = new Thickness(9, 4, 9, 4);
            _desktopToggleBtn.MouseLeftButtonUp += delegate { ToggleDesktopIconsWithRefresh(); };
            Grid.SetColumn(_desktopToggleBtn, 0);
            footerGrid.Children.Add(_desktopToggleBtn);

            _footerHintText = new TextBlock
            {
                Text = "支持直接拖入整理",
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_footerHintText, 1);
            footerGrid.Children.Add(_footerHintText);

            TextBlock collapseTxt = new TextBlock { Text = "收起 ›", FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
            _collapseFooterBtn = CreateHeaderPill(collapseTxt, "收起抽屉（快捷键 Alt+Q）");
            _collapseFooterBtn.Padding = new Thickness(9, 4, 9, 4);
            _collapseFooterBtn.MouseLeftButtonUp += delegate { CloseDrawer(); };
            Grid.SetColumn(_collapseFooterBtn, 2);
            footerGrid.Children.Add(_collapseFooterBtn);

            _footerBorder.Child = footerGrid;
            Grid.SetRow(_footerBorder, 4);
            mainGrid.Children.Add(_footerBorder);

            _rootBorder.Child = mainGrid;
            Content = _rootBorder;
        }

        private Border CreateHeaderPill(UIElement child, string tooltip)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = tooltip,
                Child = child
            };
            b.MouseEnter += delegate { if (_palette != null) b.Background = _palette.PillHoverBg; };
            b.MouseLeave += delegate { if (_palette != null) b.Background = _palette.PillBg; };
            return b;
        }

        private Border CreateHeaderIconBtn(string glyph, string tooltip)
        {
            TextBlock tb = new TextBlock
            {
                Text = glyph,
                FontSize = 13.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Border b = CreateHeaderPill(tb, tooltip);
            b.Width = 26;
            b.Height = 26;
            b.CornerRadius = new CornerRadius(13);
            return b;
        }

        // ============================================================
        // Theme & Solar Evaluation
        // ============================================================
        public void EvaluateAndApplyTheme(bool forceApply)
        {
            string info;
            bool shouldBeDay = SolarCalculator.IsDaytimeByConfig(_config, DateTime.Now, out info);
            _scheduleSummary = info;

            if (!forceApply && _palette != null && shouldBeDay == _isDayTheme)
            {
                _scheduleText.Text = _scheduleSummary;
                return;
            }

            _isDayTheme = shouldBeDay;
            _palette = _isDayTheme ? ThemeManager.CreateGalleryIvory() : ThemeManager.CreateDeepCeladon();

            ApplyPaletteToControls();
            NativeWin32.ApplyWin11Acrylic(this, _palette.IsDark, false);
            _pullTab.ApplyTheme(_palette);

            if (_config.SyncWindowsTaskbarTheme)
            {
                NativeWin32.SetWindowsTaskbarLightMode(_isDayTheme);
            }

            RebuildAll();
        }

        private void ApplyPaletteToControls()
        {
            if (_palette == null) return;

            _rootBorder.Background = _palette.PanelTint;
            _rootBorder.BorderBrush = _palette.PanelBorder;
            _titleText.Foreground = _palette.TextPrimary;
            _scheduleText.Foreground = _palette.TextSecondary;
            _scheduleText.Text = _scheduleSummary;

            _themePillText.Text = _palette.ModeBadge;
            _themePillText.Foreground = _palette.TextPrimary;
            StyleNeutralPill(_themePillBtn);
            StyleNeutralPill(_addBtn);
            StyleNeutralPill(_settingsBtn);
            StyleNeutralPill(_desktopToggleBtn);
            StyleNeutralPill(_collapseFooterBtn);

            ((TextBlock)_addBtn.Child).Foreground = _palette.TextPrimary;
            ((TextBlock)_settingsBtn.Child).Foreground = _palette.TextPrimary;
            ((TextBlock)_collapseFooterBtn.Child).Foreground = _palette.TextPrimary;

            _searchBorder.Background = _palette.SearchBg;
            _searchBorder.BorderBrush = _palette.SearchBorder;
            _searchBox.Foreground = _palette.TextPrimary;
            _searchBox.CaretBrush = _palette.TextPrimary;
            _searchPlaceholder.Foreground = _palette.TextSecondary;
            _searchClearBtn.Foreground = _palette.TextSecondary;

            Grid sg = _searchBorder.Child as Grid;
            if (sg != null && sg.Children.Count > 0 && sg.Children[0] is TextBlock)
            {
                ((TextBlock)sg.Children[0]).Foreground = _palette.TextSecondary;
            }

            _footerBorder.Background = _palette.FooterBg;
            _footerBorder.BorderBrush = _palette.Divider;
            _footerHintText.Foreground = _palette.TextSecondary;
            RefreshDesktopToggleLabel();
        }

        private void StyleNeutralPill(Border pill)
        {
            if (pill == null || _palette == null) return;
            pill.Background = _palette.PillBg;
            pill.BorderBrush = _palette.PillBorder;
        }

        private void RefreshDesktopToggleLabel()
        {
            bool visible = NativeWin32.AreDesktopIconsVisible();
            _desktopToggleText.Text = visible ? "隐藏桌面图标" : "显示桌面图标";
            if (_palette != null) _desktopToggleText.Foreground = _palette.TextPrimary;
        }

        public void ToggleDesktopIconsWithRefresh()
        {
            NativeWin32.ToggleDesktopIcons();
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            t.Tick += delegate
            {
                t.Stop();
                RefreshDesktopToggleLabel();
            };
            t.Start();
        }

        private void OnQuickToggleTheme(object sender, MouseButtonEventArgs e)
        {
            // Toggle between Day Gallery Ivory and Night Deep Celadon
            if (_isDayTheme)
            {
                _config.ThemeMode = (int)ThemeScheduleMode.AlwaysNight;
            }
            else
            {
                _config.ThemeMode = (int)ThemeScheduleMode.AlwaysDay;
            }
            ConfigStore.Save(_config);
            EvaluateAndApplyTheme(true);
        }

        // ============================================================
        // Rebuild Category Tabs & Categorized Icon Sections
        // ============================================================
        public void RebuildAll()
        {
            RebuildCategoryTabs();
            RebuildSections();
            RefreshDesktopToggleLabel();
        }

        private void RebuildCategoryTabs()
        {
            _categoryTabsPanel.Children.Clear();
            if (_palette == null) return;

            // Validate selected category still exists
            if (_selectedCategoryId != null && FindCategoryById(_selectedCategoryId) == null)
            {
                _selectedCategoryId = null;
            }

            // "全部" pill
            _categoryTabsPanel.Children.Add(CreateCategoryPill("全部", null, _selectedCategoryId == null));

            foreach (CategoryModel cat in _config.Categories)
            {
                _categoryTabsPanel.Children.Add(CreateCategoryPill(cat.Name, cat, _selectedCategoryId == cat.Id));
            }

            // "+" new category pill
            TextBlock plusTxt = new TextBlock
            {
                Text = "＋",
                FontSize = 12,
                Foreground = _palette.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Border plusPill = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Background = _palette.PillBg,
                BorderBrush = _palette.PillBorder,
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = Cursors.Hand,
                ToolTip = "新建自定义分类",
                Child = plusTxt
            };
            plusPill.MouseEnter += delegate { plusPill.Background = _palette.PillHoverBg; };
            plusPill.MouseLeave += delegate { plusPill.Background = _palette.PillBg; };
            plusPill.MouseLeftButtonUp += delegate { PromptCreateCategory(); };
            _categoryTabsPanel.Children.Add(plusPill);
        }

        private Border CreateCategoryPill(string label, CategoryModel category, bool isActive)
        {
            TextBlock tb = new TextBlock
            {
                Text = label,
                FontSize = 12,
                FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = isActive ? _palette.PillActiveText : _palette.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };

            Border pill = new Border
            {
                CornerRadius = new CornerRadius(13),
                BorderThickness = new Thickness(1),
                Background = isActive ? _palette.PillActiveBg : _palette.PillBg,
                BorderBrush = isActive ? _palette.PillActiveBg : _palette.PillBorder,
                Padding = new Thickness(11, 4, 11, 4),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = Cursors.Hand,
                AllowDrop = (category != null),
                Child = tb
            };

            pill.MouseEnter += delegate
            {
                if (!isActive) pill.Background = _palette.PillHoverBg;
            };
            pill.MouseLeave += delegate
            {
                if (!isActive) pill.Background = _palette.PillBg;
            };
            pill.MouseLeftButtonUp += delegate
            {
                _selectedCategoryId = category != null ? category.Id : null;
                RebuildAll();
            };

            if (category != null)
            {
                pill.ToolTip = "左键筛选 · 右键管理分类 · 可把图标或文件直接拖到此分类";
                pill.MouseRightButtonUp += delegate
                {
                    ShowCategoryContextMenu(category, pill);
                };
                pill.DragEnter += delegate
                {
                    pill.Background = _palette.DropHighlightBg;
                    pill.BorderBrush = _palette.DropHighlightBorder;
                };
                pill.DragLeave += delegate
                {
                    pill.Background = isActive ? _palette.PillActiveBg : _palette.PillBg;
                    pill.BorderBrush = isActive ? _palette.PillActiveBg : _palette.PillBorder;
                };
                pill.Drop += delegate(object s, DragEventArgs de)
                {
                    de.Handled = true;
                    HandleDropIntoCategory(de, category);
                };
            }

            return pill;
        }

        private void RebuildSections()
        {
            _sectionsHost.Children.Clear();
            if (_palette == null) return;

            if (CountAllItems() == 0 && string.IsNullOrEmpty(_searchQuery))
            {
                BuildEmptyState();
                return;
            }

            List<CategoryModel> visibleCats = new List<CategoryModel>();
            if (_selectedCategoryId == null)
            {
                visibleCats.AddRange(_config.Categories);
            }
            else
            {
                CategoryModel single = FindCategoryById(_selectedCategoryId);
                if (single != null) visibleCats.Add(single);
            }

            bool renderedAnySection = false;
            bool filtering = !string.IsNullOrEmpty(_searchQuery);

            for (int cIdx = 0; cIdx < visibleCats.Count; cIdx++)
            {
                CategoryModel cat = visibleCats[cIdx];
                List<ShortcutItem> items = FilterItems(cat.Items, _searchQuery);

                if (filtering && items.Count == 0) continue;
                if (!filtering && _selectedCategoryId == null && items.Count == 0 && visibleCats.Count > 1)
                {
                    // Still show empty custom category with drop hint so user can drop into it easily
                }

                if (renderedAnySection)
                {
                    Border divider = new Border
                    {
                        Height = 1,
                        Background = _palette.Divider,
                        Margin = new Thickness(2, 6, 2, 12)
                    };
                    _sectionsHost.Children.Add(divider);
                }

                renderedAnySection = true;
                _sectionsHost.Children.Add(BuildCategorySection(cat, items));
            }

            if (!renderedAnySection)
            {
                TextBlock noMatch = new TextBlock
                {
                    Text = "没有找到匹配的快捷方式或文件夹",
                    Foreground = _palette.TextSecondary,
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 40, 0, 0)
                };
                _sectionsHost.Children.Add(noMatch);
            }
        }

        private UIElement BuildCategorySection(CategoryModel category, List<ShortcutItem> items)
        {
            Border sectionBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                BorderBrush = Brushes.Transparent,
                Background = Brushes.Transparent,
                Padding = new Thickness(4, 2, 4, 6),
                AllowDrop = true
            };

            sectionBox.DragEnter += delegate
            {
                sectionBox.Background = _palette.DropHighlightBg;
                sectionBox.BorderBrush = _palette.DropHighlightBorder;
            };
            sectionBox.DragLeave += delegate
            {
                sectionBox.Background = Brushes.Transparent;
                sectionBox.BorderBrush = Brushes.Transparent;
            };
            sectionBox.Drop += delegate(object s, DragEventArgs de)
            {
                sectionBox.Background = Brushes.Transparent;
                sectionBox.BorderBrush = Brushes.Transparent;
                de.Handled = true;
                HandleDropIntoCategory(de, category);
            };

            StackPanel stack = new StackPanel();

            // Section Header Row
            Grid headRow = new Grid { Margin = new Thickness(4, 0, 4, 8) };
            headRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock titleLbl = new TextBlock
            {
                Text = string.Format("{0}  ({1})", category.Name, items.Count),
                Foreground = _palette.SectionHeader,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(titleLbl, 0);
            headRow.Children.Add(titleLbl);

            StackPanel secBtns = new StackPanel { Orientation = Orientation.Horizontal };
            TextBlock addItemLink = new TextBlock
            {
                Text = "＋ 添加",
                Foreground = _palette.TextSecondary,
                FontSize = 11,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            addItemLink.MouseLeftButtonUp += delegate { ShowAddToCategoryMenu(category, addItemLink); };
            secBtns.Children.Add(addItemLink);

            TextBlock manageLink = new TextBlock
            {
                Text = "⋯",
                Foreground = _palette.TextSecondary,
                FontSize = 13,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "管理此分类"
            };
            manageLink.MouseLeftButtonUp += delegate { ShowCategoryContextMenu(category, manageLink); };
            secBtns.Children.Add(manageLink);

            Grid.SetColumn(secBtns, 1);
            headRow.Children.Add(secBtns);
            stack.Children.Add(headRow);

            if (items.Count == 0)
            {
                Border emptyHint = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    BorderBrush = _palette.Divider,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(10, 14, 10, 14),
                    Margin = new Thickness(2, 0, 2, 4)
                };
                emptyHint.Child = new TextBlock
                {
                    Text = "可将文件、文件夹或快捷方式直接拖入此分类",
                    Foreground = _palette.TextSecondary,
                    FontSize = 11.5,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                stack.Children.Add(emptyHint);
            }
            else
            {
                WrapPanel grid = new WrapPanel();
                foreach (ShortcutItem item in items)
                {
                    grid.Children.Add(BuildItemTile(item, category));
                }
                stack.Children.Add(grid);
            }

            sectionBox.Child = stack;
            return sectionBox;
        }

        private Border BuildItemTile(ShortcutItem item, CategoryModel parentCategory)
        {
            Border tile = new Border
            {
                Width = 84,
                Height = 86,
                Margin = new Thickness(3, 3, 3, 5),
                Padding = new Thickness(4, 7, 4, 5),
                CornerRadius = new CornerRadius(10),
                Background = _palette.TileBg,
                BorderBrush = _palette.TileBorder,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = item.Name + "\n" + item.Path
            };

            StackPanel content = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top
            };

            ImageSource iconSrc = NativeWin32.GetRealShellIcon(item.Path, item.IsFolder);
            Image img = new Image
            {
                Source = iconSrc,
                Width = 38,
                Height = 38,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 5)
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            content.Children.Add(img);

            TextBlock nameLbl = new TextBlock
            {
                Text = item.Name,
                Foreground = _palette.TextPrimary,
                FontSize = 11,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 30,
                Width = 74,
                LineHeight = 14.5,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            content.Children.Add(nameLbl);
            tile.Child = content;

            tile.MouseEnter += delegate { tile.Background = _palette.TileHoverBg; };
            tile.MouseLeave += delegate { tile.Background = _palette.TileBg; };

            // Drag initiation for moving between categories + single/double click launch
            tile.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                _dragStartPoint = e.GetPosition(null);
                _draggedItem = item;
                _draggedFromCategory = parentCategory;

                if (!_config.SingleClickLaunch && e.ClickCount == 2)
                {
                    e.Handled = true;
                    LaunchAndMaybeCollapse(item);
                }
            };

            tile.PreviewMouseMove += delegate(object s, MouseEventArgs e)
            {
                if (e.LeftButton == MouseButtonState.Pressed && _draggedItem == item)
                {
                    Vector diff = _dragStartPoint - e.GetPosition(null);
                    if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance
                        || Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                    {
                        DataObject data = new DataObject("AlmondQuickBoxItem", item.Id);
                        DragDrop.DoDragDrop(tile, data, DragDropEffects.Move);
                        _draggedItem = null;
                        _draggedFromCategory = null;
                    }
                }
            };

            tile.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (_config.SingleClickLaunch)
                {
                    LaunchAndMaybeCollapse(item);
                }
            };

            tile.MouseRightButtonUp += delegate
            {
                ShowItemContextMenu(item, parentCategory, tile);
            };

            return tile;
        }

        private void BuildEmptyState()
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderBrush = _palette.Divider,
                BorderThickness = new Thickness(1),
                Background = _palette.TileBg,
                Padding = new Thickness(18, 26, 18, 26),
                Margin = new Thickness(4, 24, 4, 0)
            };

            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock
            {
                Text = "把桌面的快捷方式与文件夹收纳进来吧",
                Foreground = _palette.TextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8)
            });
            sp.Children.Add(new TextBlock
            {
                Text = "保留原版彩色图标，支持自由分类与拖拽整理",
                Foreground = _palette.TextSecondary,
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 16)
            });

            Button importBtn = PromptTextDialog.CreateSimpleButton("一键导入当前桌面图标", true, _palette);
            importBtn.HorizontalAlignment = HorizontalAlignment.Center;
            importBtn.Click += delegate { RunDesktopImport(true); };
            sp.Children.Add(importBtn);

            card.Child = sp;
            _sectionsHost.Children.Add(card);
        }

        private void LaunchAndMaybeCollapse(ShortcutItem item)
        {
            NativeWin32.LaunchItem(item.Path, false);
            if (_config.AutoCollapseOnDeactivate)
            {
                CloseDrawer();
            }
        }

        // ============================================================
        // Context Menus & Category Management
        // ============================================================
        private void OnAddMenuClicked(object sender, MouseButtonEventArgs e)
        {
            ContextMenu menu = new ContextMenu();
            AddMenuItem(menu, "新建分类...", delegate { PromptCreateCategory(); });
            menu.Items.Add(new Separator());
            CategoryModel targetCat = (_selectedCategoryId != null ? FindCategoryById(_selectedCategoryId) : null)
                ?? (_config.Categories.Count > 0 ? _config.Categories[0] : null);
            if (targetCat != null)
            {
                AddMenuItem(menu, "添加快捷方式或文件到「" + targetCat.Name + "」...", delegate { BrowseAddFiles(targetCat); });
                AddMenuItem(menu, "添加文件夹到「" + targetCat.Name + "」...", delegate { BrowseAddFolder(targetCat); });
                menu.Items.Add(new Separator());
            }
            AddMenuItem(menu, "一键导入当前桌面图标（自动分类）", delegate { RunDesktopImport(true); });
            OpenContextMenuSafe(menu, _addBtn);
        }

        private void ShowAddToCategoryMenu(CategoryModel cat, UIElement target)
        {
            ContextMenu menu = new ContextMenu();
            AddMenuItem(menu, "添加快捷方式或文件...", delegate { BrowseAddFiles(cat); });
            AddMenuItem(menu, "添加文件夹...", delegate { BrowseAddFolder(cat); });
            OpenContextMenuSafe(menu, target);
        }

        private void ShowCategoryContextMenu(CategoryModel cat, UIElement target)
        {
            ContextMenu menu = new ContextMenu();
            AddMenuItem(menu, "添加文件到此分类...", delegate { BrowseAddFiles(cat); });
            AddMenuItem(menu, "添加文件夹到此分类...", delegate { BrowseAddFolder(cat); });
            menu.Items.Add(new Separator());
            AddMenuItem(menu, "重命名分类...", delegate { PromptRenameCategory(cat); });

            int idx = _config.Categories.IndexOf(cat);
            if (idx > 0)
            {
                AddMenuItem(menu, "向前移动分类", delegate
                {
                    _config.Categories.RemoveAt(idx);
                    _config.Categories.Insert(idx - 1, cat);
                    ConfigStore.Save(_config);
                    RebuildAll();
                });
            }
            if (idx >= 0 && idx < _config.Categories.Count - 1)
            {
                AddMenuItem(menu, "向后移动分类", delegate
                {
                    _config.Categories.RemoveAt(idx);
                    _config.Categories.Insert(idx + 1, cat);
                    ConfigStore.Save(_config);
                    RebuildAll();
                });
            }

            if (_config.Categories.Count > 1)
            {
                menu.Items.Add(new Separator());
                AddMenuItem(menu, "删除此分类", delegate { DeleteCategory(cat); });
            }

            OpenContextMenuSafe(menu, target);
        }

        private void ShowItemContextMenu(ShortcutItem item, CategoryModel parentCat, UIElement target)
        {
            ContextMenu menu = new ContextMenu();
            AddMenuItem(menu, "打开", delegate { LaunchAndMaybeCollapse(item); });
            if (!item.IsFolder)
            {
                AddMenuItem(menu, "以管理员身份运行", delegate
                {
                    NativeWin32.LaunchItem(item.Path, true);
                    if (_config.AutoCollapseOnDeactivate) CloseDrawer();
                });
            }
            AddMenuItem(menu, "打开文件所在位置", delegate { NativeWin32.OpenContainingFolder(item.Path); });
            menu.Items.Add(new Separator());

            // Move to category submenu
            MenuItem moveSub = new MenuItem { Header = "移动到分类" };
            foreach (CategoryModel cat in _config.Categories)
            {
                if (cat.Id == parentCat.Id) continue;
                CategoryModel dest = cat;
                AddMenuItem(moveSub, dest.Name, delegate
                {
                    MoveItemToCategory(item, parentCat, dest);
                });
            }
            if (moveSub.Items.Count > 0)
            {
                menu.Items.Add(moveSub);
            }

            AddMenuItem(menu, "重命名显示名称...", delegate
            {
                _suppressAutoCollapse = true;
                try
                {
                    PromptTextDialog dlg = new PromptTextDialog("重命名", "输入在抽屉中显示的名称（不修改原文件名）：", item.Name, _palette);
                    if (dlg.ShowDialog() == true)
                    {
                        item.Name = dlg.ResultText;
                        ConfigStore.Save(_config);
                        RebuildSections();
                    }
                }
                finally { _suppressAutoCollapse = false; }
            });

            menu.Items.Add(new Separator());
            AddMenuItem(menu, "从抽屉移除（不删原文件）", delegate
            {
                parentCat.Items.Remove(item);
                ConfigStore.Save(_config);
                RebuildSections();
            });

            OpenContextMenuSafe(menu, target);
        }

        private void AddMenuItem(ItemsControl parent, string header, Action onClick)
        {
            MenuItem mi = new MenuItem { Header = header };
            mi.Click += delegate { onClick(); };
            parent.Items.Add(mi);
        }

        private void OpenContextMenuSafe(ContextMenu menu, UIElement target)
        {
            _suppressAutoCollapse = true;
            menu.PlacementTarget = target;
            menu.Closed += delegate { _suppressAutoCollapse = false; };
            menu.IsOpen = true;
        }

        private void PromptCreateCategory()
        {
            _suppressAutoCollapse = true;
            try
            {
                PromptTextDialog dlg = new PromptTextDialog("新建分类", "请输入新分类名称（如：课程资料、设计工具、游戏）：", "", _palette);
                if (dlg.ShowDialog() == true)
                {
                    CategoryModel created = new CategoryModel(dlg.ResultText);
                    _config.Categories.Add(created);
                    _selectedCategoryId = created.Id;
                    ConfigStore.Save(_config);
                    RebuildAll();
                }
            }
            finally { _suppressAutoCollapse = false; }
        }

        private void PromptRenameCategory(CategoryModel cat)
        {
            _suppressAutoCollapse = true;
            try
            {
                PromptTextDialog dlg = new PromptTextDialog("重命名分类", "输入新的分类名称：", cat.Name, _palette);
                if (dlg.ShowDialog() == true)
                {
                    cat.Name = dlg.ResultText;
                    ConfigStore.Save(_config);
                    RebuildAll();
                }
            }
            finally { _suppressAutoCollapse = false; }
        }

        private void DeleteCategory(CategoryModel cat)
        {
            _suppressAutoCollapse = true;
            try
            {
                string msg = cat.Items.Count > 0
                    ? string.Format("确定删除分类「{0}」吗？\n其中的 {1} 个图标会自动安全移入第一个分类，不会删除本机原文件。", cat.Name, cat.Items.Count)
                    : string.Format("确定删除空分类「{0}」吗？", cat.Name);
                if (MessageBox.Show(msg, "删除分类", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    int idx = _config.Categories.IndexOf(cat);
                    _config.Categories.Remove(cat);
                    if (_config.Categories.Count > 0 && cat.Items.Count > 0)
                    {
                        _config.Categories[0].Items.AddRange(cat.Items);
                    }
                    if (_selectedCategoryId == cat.Id) _selectedCategoryId = null;
                    ConfigStore.Save(_config);
                    RebuildAll();
                }
            }
            finally { _suppressAutoCollapse = false; }
        }

        private void BrowseAddFiles(CategoryModel cat)
        {
            _suppressAutoCollapse = true;
            try
            {
                OpenFileDialog ofd = new OpenFileDialog
                {
                    Title = "选择要添加到「" + cat.Name + "」的快捷方式或文件",
                    Multiselect = true,
                    DereferenceLinks = false,
                    Filter = "所有文件 (*.*)|*.*|快捷方式 (*.lnk;*.url)|*.lnk;*.url|应用程序 (*.exe)|*.exe"
                };
                if (ofd.ShowDialog() == true)
                {
                    AddPathsToCategory(ofd.FileNames, cat);
                }
            }
            finally { _suppressAutoCollapse = false; }
        }

        private void BrowseAddFolder(CategoryModel cat)
        {
            _suppressAutoCollapse = true;
            try
            {
                using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                {
                    fbd.Description = "选择要添加到「" + cat.Name + "」的文件夹";
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(fbd.SelectedPath))
                    {
                        AddPathsToCategory(new string[] { fbd.SelectedPath }, cat);
                    }
                }
            }
            finally { _suppressAutoCollapse = false; }
        }

        public void RunDesktopImport(bool showToast)
        {
            int added = DesktopImporter.ImportFromDesktop(_config);
            ConfigStore.Save(_config);
            RebuildAll();
            if (showToast)
            {
                _suppressAutoCollapse = true;
                try
                {
                    string msg = added > 0
                        ? string.Format("已从桌面导入并自动归类 {0} 个快捷方式/文件夹（均保留原版图标，未修改桌面原文件）。", added)
                        : "桌面上的快捷方式和文件夹都已经全部在抽屉里啦～";
                    MessageBox.Show(msg, "导入完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                finally { _suppressAutoCollapse = false; }
            }
        }

        public void OpenSettingsDialog()
        {
            _suppressAutoCollapse = true;
            try
            {
                SettingsDialog dlg = new SettingsDialog(
                    _config,
                    _palette,
                    delegate { RunDesktopImport(true); },
                    delegate { ToggleDesktopIconsWithRefresh(); });

                if (dlg.ShowDialog() == true)
                {
                    _pullTab.Topmost = _config.PullTabTopmost;
                    ApplyWindowGeometry(_isOpen);
                    EvaluateAndApplyTheme(true);
                    SyncPullTabPosition();
                }
            }
            finally { _suppressAutoCollapse = false; }
        }

        // ============================================================
        // Drag-and-Drop Handling (External Files + Internal Move)
        // ============================================================
        private void OnWindowDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
            else if (e.Data.GetDataPresent("AlmondQuickBoxItem"))
            {
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
        }

        private void OnWindowDrop(object sender, DragEventArgs e)
        {
            CategoryModel target = (_selectedCategoryId != null ? FindCategoryById(_selectedCategoryId) : null)
                ?? (_config.Categories.Count > 0 ? _config.Categories[0] : null);
            if (target != null)
            {
                HandleDropIntoCategory(e, target);
            }
        }

        private void HandleDropIntoCategory(DragEventArgs e, CategoryModel targetCategory)
        {
            if (e.Data.GetDataPresent("AlmondQuickBoxItem"))
            {
                if (_draggedItem != null && _draggedFromCategory != null && _draggedFromCategory.Id != targetCategory.Id)
                {
                    MoveItemToCategory(_draggedItem, _draggedFromCategory, targetCategory);
                }
                _draggedItem = null;
                _draggedFromCategory = null;
                return;
            }

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0)
                {
                    AddPathsToCategory(files, targetCategory);
                }
            }
        }

        private void AddPathsToCategory(string[] paths, CategoryModel targetCategory)
        {
            bool changed = false;
            foreach (string rawPath in paths)
            {
                if (string.IsNullOrWhiteSpace(rawPath)) continue;
                bool isDir = Directory.Exists(rawPath);
                bool isFile = File.Exists(rawPath);
                if (!isDir && !isFile) continue;

                // Prevent duplicate inside same category
                bool exists = false;
                foreach (ShortcutItem existing in targetCategory.Items)
                {
                    if (string.Equals(existing.Path, rawPath, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }
                if (exists) continue;

                targetCategory.Items.Add(new ShortcutItem
                {
                    Name = DesktopImporter.GetCleanDisplayName(rawPath, isDir),
                    Path = rawPath,
                    IsFolder = isDir
                });
                changed = true;
            }

            if (changed)
            {
                ConfigStore.Save(_config);
                RebuildAll();
            }
        }

        private void MoveItemToCategory(ShortcutItem item, CategoryModel fromCat, CategoryModel toCat)
        {
            if (fromCat == null || toCat == null || fromCat.Id == toCat.Id) return;
            fromCat.Items.Remove(item);
            toCat.Items.Add(item);
            ConfigStore.Save(_config);
            RebuildAll();
        }

        // ============================================================
        // Geometry & Smooth Slide-In / Slide-Out Animation
        // ============================================================
        private void ApplyWindowGeometry(bool visiblePosition)
        {
            Rect workArea = SystemParameters.WorkArea;
            Width = _config.DrawerWidth;
            Height = Math.Max(460, workArea.Height - 36);
            Top = workArea.Top + 18;
            double openLeft = workArea.Right - Width - 14;
            Left = visiblePosition ? openLeft : (workArea.Right + 24);
        }

        private void SyncPullTabPosition()
        {
            Rect workArea = SystemParameters.WorkArea;
            double openLeft = workArea.Right - Width - 14;
            _pullTab.SetDrawerState(_isOpen, openLeft, workArea);
        }

        public void ToggleDrawer()
        {
            if (_isOpen) CloseDrawer();
            else OpenDrawer();
        }

        public void OpenDrawer()
        {
            OpenDrawer(true);
        }

        public void OpenDrawer(bool activateWindow)
        {
            if (_isOpen || _isAnimating) return;
            _isAnimating = true;

            Rect workArea = SystemParameters.WorkArea;
            Width = _config.DrawerWidth;
            Height = Math.Max(460, workArea.Height - 36);
            Top = workArea.Top + 18;

            double startLeft = workArea.Right + 16;
            double targetLeft = workArea.Right - Width - 14;

            Left = startLeft;
            Opacity = 0;
            Show();
            EvaluateAndApplyTheme(false);
            RefreshDesktopToggleLabel();
            if (activateWindow)
            {
                Activate();
            }

            DoubleAnimation slideIn = new DoubleAnimation
            {
                From = startLeft,
                To = targetLeft,
                Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            DoubleAnimation fadeIn = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(180)
            };

            slideIn.Completed += delegate
            {
                BeginAnimation(LeftProperty, null);
                BeginAnimation(OpacityProperty, null);
                Left = targetLeft;
                Opacity = 1;
                _isOpen = true;
                _isAnimating = false;
                SyncPullTabPosition();
            };

            BeginAnimation(LeftProperty, slideIn);
            BeginAnimation(OpacityProperty, fadeIn);
            _pullTab.SetDrawerState(true, targetLeft, workArea);
        }

        private static void ApplySlimScrollbarStyle(ScrollViewer sv)
        {
            try
            {
                string xaml =
                    "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>" +
                    "  <Setter Property='Width' Value='6'/>" +
                    "  <Setter Property='MinWidth' Value='6'/>" +
                    "  <Setter Property='Background' Value='Transparent'/>" +
                    "  <Setter Property='Template'>" +
                    "    <Setter.Value>" +
                    "      <ControlTemplate TargetType='ScrollBar'>" +
                    "        <Grid Background='Transparent' Margin='1,4,1,4'>" +
                    "          <Track Name='PART_Track' IsDirectionReversed='True'>" +
                    "            <Track.Thumb>" +
                    "              <Thumb>" +
                    "                <Thumb.Template>" +
                    "                  <ControlTemplate TargetType='Thumb'>" +
                    "                    <Border CornerRadius='3' Background='#6688A09E'/>" +
                    "                  </ControlTemplate>" +
                    "                </Thumb.Template>" +
                    "              </Thumb>" +
                    "            </Track.Thumb>" +
                    "          </Track>" +
                    "        </Grid>" +
                    "      </ControlTemplate>" +
                    "    </Setter.Value>" +
                    "  </Setter>" +
                    "</Style>";
                Style style = (Style)System.Windows.Markup.XamlReader.Parse(xaml);
                sv.Resources.Add(typeof(ScrollBar), style);
            }
            catch { }
        }

        public void CloseDrawer()
        {
            if (!_isOpen || _isAnimating) return;
            _isAnimating = true;

            Rect workArea = SystemParameters.WorkArea;
            double startLeft = Left;
            double endLeft = workArea.Right + 20;

            DoubleAnimation slideOut = new DoubleAnimation
            {
                From = startLeft,
                To = endLeft,
                Duration = TimeSpan.FromMilliseconds(180),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            DoubleAnimation fadeOut = new DoubleAnimation
            {
                From = 1,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(160)
            };

            slideOut.Completed += delegate
            {
                BeginAnimation(LeftProperty, null);
                BeginAnimation(OpacityProperty, null);
                Hide();
                Left = endLeft;
                Opacity = 1;
                _isOpen = false;
                _isAnimating = false;
                SyncPullTabPosition();
            };

            BeginAnimation(LeftProperty, slideOut);
            BeginAnimation(OpacityProperty, fadeOut);
            _pullTab.SetDrawerState(false, endLeft, workArea);
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            if (!_config.AutoCollapseOnDeactivate || !_isOpen || _isAnimating || _suppressAutoCollapse)
                return;

            // Delay briefly so clicking the PullTab does not double-toggle
            DispatcherTimer delay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
            delay.Tick += delegate
            {
                delay.Stop();
                if (!_suppressAutoCollapse && _isOpen && !IsActive && !_pullTab.IsActive && !_pullTab.IsMouseOver)
                {
                    CloseDrawer();
                }
            };
            delay.Start();
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (!string.IsNullOrEmpty(_searchBox.Text))
                {
                    _searchBox.Text = "";
                }
                else
                {
                    CloseDrawer();
                }
            }
        }

        // ============================================================
        // Helpers
        // ============================================================
        private CategoryModel FindCategoryById(string id)
        {
            foreach (CategoryModel cat in _config.Categories)
            {
                if (cat.Id == id) return cat;
            }
            return null;
        }

        private int CountAllItems()
        {
            int n = 0;
            foreach (CategoryModel cat in _config.Categories)
            {
                n += cat.Items.Count;
            }
            return n;
        }

        private static List<ShortcutItem> FilterItems(List<ShortcutItem> items, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return items;
            List<ShortcutItem> result = new List<ShortcutItem>();
            string lower = query.ToLowerInvariant();
            foreach (ShortcutItem item in items)
            {
                if ((item.Name != null && item.Name.ToLowerInvariant().Contains(lower))
                    || (item.Path != null && item.Path.ToLowerInvariant().Contains(lower)))
                {
                    result.Add(item);
                }
            }
            return result;
        }
    }
}
