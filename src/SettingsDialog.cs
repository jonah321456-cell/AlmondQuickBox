using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AlmondQuickBox
{
    public class PromptTextDialog : Window
    {
        private TextBox _inputBox;
        public string ResultText { get; private set; }

        public PromptTextDialog(string title, string prompt, string initialValue, AlmondPalette palette)
        {
            Title = title;
            Width = 360;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            Background = palette.DialogBg;
            FontFamily = ThemeManager.UiFont;

            StackPanel root = new StackPanel { Margin = new Thickness(20) };

            TextBlock lbl = new TextBlock
            {
                Text = prompt,
                Foreground = palette.TextPrimary,
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                Margin = new Thickness(0, 0, 0, 10)
            };
            root.Children.Add(lbl);

            _inputBox = new TextBox
            {
                Text = initialValue ?? "",
                FontSize = 13.5,
                Padding = new Thickness(8, 6, 8, 6),
                Background = palette.DialogInputBg,
                Foreground = palette.TextPrimary,
                CaretBrush = palette.TextPrimary,
                BorderBrush = palette.SearchBorder,
                BorderThickness = new Thickness(1)
            };
            root.Children.Add(_inputBox);

            StackPanel btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0)
            };

            Button cancelBtn = CreateSimpleButton("取消", false, palette);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += delegate { DialogResult = false; Close(); };

            Button okBtn = CreateSimpleButton("确定", true, palette);
            okBtn.IsDefault = true;
            okBtn.Click += delegate
            {
                string txt = _inputBox.Text != null ? _inputBox.Text.Trim() : "";
                if (string.IsNullOrWhiteSpace(txt)) return;
                ResultText = txt;
                DialogResult = true;
                Close();
            };

            cancelBtn.IsCancel = true;
            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(okBtn);
            root.Children.Add(btnRow);

            Content = root;
            Loaded += delegate
            {
                _inputBox.Focus();
                _inputBox.SelectAll();
            };
        }

        public static Button CreateSimpleButton(string text, bool accent, AlmondPalette palette)
        {
            Button btn = new Button
            {
                Content = text,
                Padding = new Thickness(14, 6, 14, 6),
                FontSize = 12.5,
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = accent ? palette.AccentButtonBg : palette.DialogCardBg,
                Foreground = accent ? palette.AccentButtonText : palette.TextPrimary,
                BorderBrush = palette.PillBorder,
                BorderThickness = new Thickness(1)
            };
            return btn;
        }
    }

    public class SettingsDialog : Window
    {
        private readonly AppConfig _config;
        private readonly AlmondPalette _palette;
        private readonly Action _onImportDesktop;
        private readonly Action _onToggleDesktopIcons;

        private ComboBox _modeCombo;
        private ComboBox _cityCombo;
        private TextBox _latBox;
        private TextBox _lonBox;
        private TextBlock _solarPreviewText;
        private TextBox _dayStartBox;
        private TextBox _nightStartBox;
        private StackPanel _solarPanel;
        private StackPanel _fixedTimePanel;

        private CheckBox _singleClickCheck;
        private CheckBox _autoCollapseCheck;
        private CheckBox _topmostCheck;
        private CheckBox _syncTaskbarCheck;
        private CheckBox _startupCheck;
        private Slider _widthSlider;
        private TextBlock _widthValueText;
        private Button _autoLocateBtn;

        public SettingsDialog(AppConfig config, AlmondPalette palette, Action onImportDesktop, Action onToggleDesktopIcons)
        {
            _config = config;
            _palette = palette;
            _onImportDesktop = onImportDesktop;
            _onToggleDesktopIcons = onToggleDesktopIcons;

            Title = "杏花收纳盒 · 设置";
            Width = 460;
            Height = 610;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            Background = palette.DialogBg;
            FontFamily = ThemeManager.UiFont;

            BuildUi();
            LoadValues();
            UpdateSolarPreview();
        }

        private void BuildUi()
        {
            Grid outer = new Grid();
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(20, 16, 20, 10)
            };

            StackPanel content = new StackPanel();

            // --- Card 1: Day/Night & Sunrise/Sunset ---
            Border themeCard = CreateCard();
            StackPanel themeStack = new StackPanel();
            themeStack.Children.Add(CreateSectionTitle("日夜双色与日出日落切换"));

            themeStack.Children.Add(CreateFieldLabel("切换模式"));
            _modeCombo = new ComboBox { Margin = new Thickness(0, 4, 0, 10), Padding = new Thickness(8, 5, 8, 5) };
            _modeCombo.Items.Add("根据日出日落自动切换（推荐）");
            _modeCombo.Items.Add("按固定时间自动切换");
            _modeCombo.Items.Add("始终使用画廊暖白（白天版）");
            _modeCombo.Items.Add("始终使用深青釉（夜晚版）");
            _modeCombo.SelectionChanged += delegate { UpdateModeVisibility(); UpdateSolarPreview(); };
            themeStack.Children.Add(_modeCombo);

            // Sunrise/sunset location panel
            _solarPanel = new StackPanel();
            Grid cityRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            cityRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cityRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            cityRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _cityCombo = new ComboBox { Padding = new Thickness(8, 5, 8, 5) };
            foreach (CityPreset city in SolarCalculator.ChinaCities)
            {
                _cityCombo.Items.Add(city);
            }
            _cityCombo.SelectionChanged += delegate
            {
                CityPreset selected = _cityCombo.SelectedItem as CityPreset;
                if (selected != null)
                {
                    _latBox.Text = selected.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
                    _lonBox.Text = selected.Longitude.ToString("0.####", CultureInfo.InvariantCulture);
                    UpdateSolarPreview();
                }
            };
            Grid.SetColumn(_cityCombo, 0);
            cityRow.Children.Add(_cityCombo);

            _autoLocateBtn = PromptTextDialog.CreateSimpleButton("自动定位", false, _palette);
            _autoLocateBtn.Click += OnAutoLocateClicked;
            Grid.SetColumn(_autoLocateBtn, 2);
            cityRow.Children.Add(_autoLocateBtn);
            _solarPanel.Children.Add(CreateFieldLabel("所在城市（用于离线精确计算日出日落）"));
            _solarPanel.Children.Add(cityRow);

            Grid coordRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            coordRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            coordRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            coordRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            coordRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            coordRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock latLbl = CreateInlineLabel("纬度 ");
            Grid.SetColumn(latLbl, 0);
            coordRow.Children.Add(latLbl);

            _latBox = CreateInputBox();
            _latBox.TextChanged += delegate { UpdateSolarPreview(); };
            Grid.SetColumn(_latBox, 1);
            coordRow.Children.Add(_latBox);

            TextBlock lonLbl = CreateInlineLabel("经度 ");
            Grid.SetColumn(lonLbl, 3);
            coordRow.Children.Add(lonLbl);

            _lonBox = CreateInputBox();
            _lonBox.TextChanged += delegate { UpdateSolarPreview(); };
            Grid.SetColumn(_lonBox, 4);
            coordRow.Children.Add(_lonBox);
            _solarPanel.Children.Add(coordRow);

            _solarPreviewText = new TextBlock
            {
                Foreground = _palette.TextSecondary,
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 6)
            };
            _solarPanel.Children.Add(_solarPreviewText);
            themeStack.Children.Add(_solarPanel);

            // Fixed time panel
            _fixedTimePanel = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
            Grid timeRow = new Grid();
            timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock dayLbl = CreateInlineLabel("画廊白开始 ");
            Grid.SetColumn(dayLbl, 0);
            timeRow.Children.Add(dayLbl);

            _dayStartBox = CreateInputBox();
            Grid.SetColumn(_dayStartBox, 1);
            timeRow.Children.Add(_dayStartBox);

            TextBlock nightLbl = CreateInlineLabel("深青釉开始 ");
            Grid.SetColumn(nightLbl, 3);
            timeRow.Children.Add(nightLbl);

            _nightStartBox = CreateInputBox();
            Grid.SetColumn(_nightStartBox, 4);
            timeRow.Children.Add(_nightStartBox);

            _fixedTimePanel.Children.Add(timeRow);
            themeStack.Children.Add(_fixedTimePanel);

            _syncTaskbarCheck = CreateCheckBox("日夜切换时同步切换 Windows 任务栏浅/深色");
            themeStack.Children.Add(_syncTaskbarCheck);

            themeCard.Child = themeStack;
            content.Children.Add(themeCard);

            // --- Card 2: Behavior ---
            Border behaviorCard = CreateCard();
            StackPanel behStack = new StackPanel();
            behStack.Children.Add(CreateSectionTitle("抽屉交互与启动"));

            _singleClickCheck = CreateCheckBox("单击图标直接打开（取消勾选改为双击打开）");
            behStack.Children.Add(_singleClickCheck);

            _autoCollapseCheck = CreateCheckBox("点击抽屉外空白处时自动收起");
            behStack.Children.Add(_autoCollapseCheck);

            _topmostCheck = CreateCheckBox("右侧边缘小拉手始终置顶（任意软件界面都能呼出）");
            behStack.Children.Add(_topmostCheck);

            _startupCheck = CreateCheckBox("随 Windows 开机自动启动");
            behStack.Children.Add(_startupCheck);

            Grid widthRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            widthRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            widthRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            widthRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock wLbl = CreateInlineLabel("抽屉宽度 ");
            Grid.SetColumn(wLbl, 0);
            widthRow.Children.Add(wLbl);

            _widthSlider = new Slider
            {
                Minimum = 350,
                Maximum = 540,
                TickFrequency = 10,
                IsSnapToTickEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 8, 0)
            };
            _widthSlider.ValueChanged += delegate
            {
                if (_widthValueText != null)
                    _widthValueText.Text = ((int)_widthSlider.Value) + " px";
            };
            Grid.SetColumn(_widthSlider, 1);
            widthRow.Children.Add(_widthSlider);

            _widthValueText = CreateInlineLabel("408 px");
            Grid.SetColumn(_widthValueText, 2);
            widthRow.Children.Add(_widthValueText);
            behStack.Children.Add(widthRow);

            behaviorCard.Child = behStack;
            content.Children.Add(behaviorCard);

            // --- Card 3: Quick Tools ---
            Border toolCard = CreateCard();
            StackPanel toolStack = new StackPanel();
            toolStack.Children.Add(CreateSectionTitle("快捷维护"));

            WrapPanel toolBtns = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            Button importBtn = PromptTextDialog.CreateSimpleButton("一键导入桌面图标", false, _palette);
            importBtn.Margin = new Thickness(0, 0, 8, 8);
            importBtn.Click += delegate { if (_onImportDesktop != null) _onImportDesktop(); };
            toolBtns.Children.Add(importBtn);

            Button toggleDeskBtn = PromptTextDialog.CreateSimpleButton("隐藏 / 显示桌面图标", false, _palette);
            toggleDeskBtn.Margin = new Thickness(0, 0, 8, 8);
            toggleDeskBtn.Click += delegate { if (_onToggleDesktopIcons != null) _onToggleDesktopIcons(); };
            toolBtns.Children.Add(toggleDeskBtn);

            Button openDirBtn = PromptTextDialog.CreateSimpleButton("打开配置文件夹", false, _palette);
            openDirBtn.Margin = new Thickness(0, 0, 8, 8);
            openDirBtn.Click += delegate
            {
                try { Process.Start("explorer.exe", ConfigStore.BaseDir); } catch { }
            };
            toolBtns.Children.Add(openDirBtn);

            toolStack.Children.Add(toolBtns);
            toolCard.Child = toolStack;
            content.Children.Add(toolCard);

            sv.Content = content;
            Grid.SetRow(sv, 0);
            outer.Children.Add(sv);

            // Footer buttons
            Border footer = new Border
            {
                Background = _palette.DialogCardBg,
                BorderBrush = _palette.Divider,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(20, 12, 20, 12)
            };
            StackPanel btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Button cancelBtn = PromptTextDialog.CreateSimpleButton("取消", false, _palette);
            cancelBtn.Margin = new Thickness(0, 0, 10, 0);
            cancelBtn.IsCancel = true;
            cancelBtn.Click += delegate { DialogResult = false; Close(); };

            Button saveBtn = PromptTextDialog.CreateSimpleButton("保存并应用", true, _palette);
            saveBtn.IsDefault = true;
            saveBtn.Click += OnSaveClicked;

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(saveBtn);
            footer.Child = btnRow;
            Grid.SetRow(footer, 1);
            outer.Children.Add(footer);

            Content = outer;
        }

        private void LoadValues()
        {
            _modeCombo.SelectedIndex = Math.Max(0, Math.Min(3, _config.ThemeMode));

            bool matchedCity = false;
            for (int i = 0; i < _cityCombo.Items.Count; i++)
            {
                CityPreset p = _cityCombo.Items[i] as CityPreset;
                if (p != null && string.Equals(p.Name, _config.CityName, StringComparison.OrdinalIgnoreCase))
                {
                    _cityCombo.SelectedIndex = i;
                    matchedCity = true;
                    break;
                }
            }
            if (!matchedCity && !string.IsNullOrWhiteSpace(_config.CityName))
            {
                CityPreset custom = new CityPreset(_config.CityName, _config.Latitude, _config.Longitude);
                _cityCombo.Items.Insert(0, custom);
                _cityCombo.SelectedIndex = 0;
            }

            _latBox.Text = _config.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
            _lonBox.Text = _config.Longitude.ToString("0.####", CultureInfo.InvariantCulture);
            _dayStartBox.Text = _config.FixedDayStart;
            _nightStartBox.Text = _config.FixedNightStart;

            _singleClickCheck.IsChecked = _config.SingleClickLaunch;
            _autoCollapseCheck.IsChecked = _config.AutoCollapseOnDeactivate;
            _topmostCheck.IsChecked = _config.PullTabTopmost;
            _syncTaskbarCheck.IsChecked = _config.SyncWindowsTaskbarTheme;
            _startupCheck.IsChecked = NativeWin32.IsStartupEnabled();
            _widthSlider.Value = _config.DrawerWidth;
            _widthValueText.Text = _config.DrawerWidth + " px";

            UpdateModeVisibility();
        }

        private void UpdateModeVisibility()
        {
            int idx = _modeCombo.SelectedIndex;
            _solarPanel.Visibility = (idx == (int)ThemeScheduleMode.SunriseSunset) ? Visibility.Visible : Visibility.Collapsed;
            _fixedTimePanel.Visibility = (idx == (int)ThemeScheduleMode.FixedTime) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateSolarPreview()
        {
            double lat, lon;
            if (double.TryParse(_latBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out lat)
                && double.TryParse(_lonBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out lon)
                && lat >= -85 && lat <= 85 && lon >= -180 && lon <= 180)
            {
                SolarTimes s = SolarCalculator.Calculate(DateTime.Now, lat, lon);
                string phase = s.IsDaytimeNow ? "当前为白天（画廊暖白）" : "当前为日落后（深青釉）";
                _solarPreviewText.Text = string.Format("今日 {0}  ·  {1}", s.SummaryText, phase);
            }
            else
            {
                _solarPreviewText.Text = "请输入有效经纬度（纬度 -85~85，经度 -180~180）";
            }
        }

        private void OnAutoLocateClicked(object sender, RoutedEventArgs e)
        {
            _autoLocateBtn.IsEnabled = false;
            _autoLocateBtn.Content = "定位中...";

            ThreadPool.QueueUserWorkItem(delegate
            {
                CityPreset detected = SolarCalculator.TryAutoDetectLocation();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _autoLocateBtn.IsEnabled = true;
                    _autoLocateBtn.Content = "自动定位";
                    if (detected != null)
                    {
                        _cityCombo.Items.Insert(0, detected);
                        _cityCombo.SelectedIndex = 0;
                        _latBox.Text = detected.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
                        _lonBox.Text = detected.Longitude.ToString("0.####", CultureInfo.InvariantCulture);
                        UpdateSolarPreview();
                    }
                    else
                    {
                        MessageBox.Show("未能连接网络定位服务，可直接从下拉列表选择你所在的城市（离线即可精确计算日出日落）。",
                            "自动定位", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }));
            });
        }

        private void OnSaveClicked(object sender, RoutedEventArgs e)
        {
            double lat, lon;
            if (!double.TryParse(_latBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out lat)
                || !double.TryParse(_lonBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out lon)
                || lat < -85 || lat > 85 || lon < -180 || lon > 180)
            {
                MessageBox.Show("请检查纬度与经度数值是否有效。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _config.ThemeMode = Math.Max(0, _modeCombo.SelectedIndex);
            CityPreset selectedCity = _cityCombo.SelectedItem as CityPreset;
            _config.CityName = selectedCity != null ? selectedCity.Name : _config.CityName;
            _config.Latitude = lat;
            _config.Longitude = lon;
            _config.FixedDayStart = string.IsNullOrWhiteSpace(_dayStartBox.Text) ? "07:00" : _dayStartBox.Text.Trim();
            _config.FixedNightStart = string.IsNullOrWhiteSpace(_nightStartBox.Text) ? "19:00" : _nightStartBox.Text.Trim();

            _config.SingleClickLaunch = _singleClickCheck.IsChecked == true;
            _config.AutoCollapseOnDeactivate = _autoCollapseCheck.IsChecked == true;
            _config.PullTabTopmost = _topmostCheck.IsChecked == true;
            _config.SyncWindowsTaskbarTheme = _syncTaskbarCheck.IsChecked == true;
            _config.StartWithWindows = _startupCheck.IsChecked == true;
            _config.DrawerWidth = (int)_widthSlider.Value;

            NativeWin32.SetStartupWithWindows(_config.StartWithWindows);
            ConfigStore.Save(_config);
            DialogResult = true;
            Close();
        }

        private Border CreateCard()
        {
            return new Border
            {
                Background = _palette.DialogCardBg,
                BorderBrush = _palette.Divider,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 12)
            };
        }

        private TextBlock CreateSectionTitle(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = _palette.TextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            };
        }

        private TextBlock CreateFieldLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = _palette.TextSecondary,
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 2)
            };
        }

        private TextBlock CreateInlineLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = _palette.TextSecondary,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private TextBox CreateInputBox()
        {
            return new TextBox
            {
                Padding = new Thickness(7, 4, 7, 4),
                FontSize = 12.5,
                Background = _palette.DialogInputBg,
                Foreground = _palette.TextPrimary,
                CaretBrush = _palette.TextPrimary,
                BorderBrush = _palette.SearchBorder,
                BorderThickness = new Thickness(1)
            };
        }

        private CheckBox CreateCheckBox(string text)
        {
            return new CheckBox
            {
                Content = text,
                Foreground = _palette.TextPrimary,
                FontSize = 12.5,
                Margin = new Thickness(0, 4, 0, 4)
            };
        }
    }
}
