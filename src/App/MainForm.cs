using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using ChatGptProxy.Core;

namespace ChatGptProxy.App
{
    public class MainForm : Form
    {
        private ProxyConfig _config;
        private LocalBridgeServer _bridge;
        private ThemePalette _palette;
        private ThemeMode _themeMode;
        private bool _isZh;
        private bool _suppressUiEvents;
        private bool _allowExit;
        private bool _minimizedTipShown;
        private bool _autoLaunchOnStart;
        private bool _startMinimized;
        private bool _lastBrokenNotified;
        private bool _pauseTunnelScroll;
        private bool _isTestingConn;
        private bool _isRunningDoctor;
        private bool _passwordVisible;
        private int _activeTabIndex;
        private int _loginWindowRemainingSeconds;

        private List<DetectedProxy> _lastScannedProxies;
        private DoctorReport _lastDoctorReport;
        private readonly List<ModernCardPanel> _allCards = new List<ModernCardPanel>();
        private readonly List<ModernButton> _allButtons = new List<ModernButton>();
        private readonly List<ModernToggleSwitch> _allSwitches = new List<ModernToggleSwitch>();
        private readonly List<Control> _primaryLabels = new List<Control>();
        private readonly List<Control> _secondaryLabels = new List<Control>();
        private readonly List<Control> _inputControls = new List<Control>();

        private Timer _statsTimer;
        private Timer _loginTimer;
        private Font _doctorCardTitleFont;
        private Font _doctorCardDetailFont;
        private Font _doctorCardSugFont;

        // Icons & Tray
        private Icon _iconActive;
        private Icon _iconStopped;
        private Icon _iconBroken;
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayShowItem;
        private ToolStripMenuItem _trayLaunchItem;
        private ToolStripMenuItem _trayBridgeItem;
        private ToolStripMenuItem _trayLoginItem;
        private ToolStripMenuItem _trayKillSwitchItem;
        private ToolStripMenuItem _trayLogsItem;
        private ToolStripMenuItem _trayExitItem;

        // Top Header
        private Panel _headerPanel;
        private PictureBox _headerLogoBox;
        private Label _lblTitle;
        private Label _lblSubtitle;
        private ComboBox _cmbTheme;
        private ComboBox _cmbLanguage;
        private Label _lblThemeCaption;
        private Label _lblLangCaption;
        private ModernButton _btnLoginWindow;
        private ModernButton _btnLaunchChatGpt;

        // Kill Switch Alert Banner
        private Panel _killBanner;
        private Label _lblKillBannerTitle;
        private Label _lblKillBannerDesc;
        private ModernButton _btnKillBannerReset;

        // KPI Bar & Tabs
        private TableLayoutPanel _kpiRow;
        private ModernCardPanel _kpiBridgeCard;
        private Label _lblKpiBridgeTitle;
        private Label _lblKpiBridgeValue;
        private Label _lblKpiBridgeSub;
        private ModernCardPanel _kpiConnCard;
        private Label _lblKpiConnTitle;
        private Label _lblKpiConnValue;
        private Label _lblKpiConnSub;
        private ModernCardPanel _kpiTrafficCard;
        private Label _lblKpiTrafficTitle;
        private Label _lblKpiTrafficValue;
        private Label _lblKpiTrafficSub;
        private ModernCardPanel _kpiGuardCard;
        private Label _lblKpiGuardTitle;
        private Label _lblKpiGuardValue;
        private Label _lblKpiGuardSub;

        private Panel _tabBarPanel;
        private ModernButton _btnTabOverview;
        private ModernButton _btnTabDoctor;
        private ModernButton _btnTabLogs;
        private Panel _tabContentHost;

        // Tab 0: Overview
        private Panel _overviewPage;
        private ModernCardPanel _cardProxy;
        private Label _lblCardProxyTitle;
        private ModernToggleSwitch _chkProxyEnabled;
        private Label _lblScanCaption;
        private ComboBox _cmbScannedProxies;
        private ModernButton _btnScanPorts;
        private Label _lblProto;
        private ComboBox _cmbProxyType;
        private Label _lblHost;
        private TextBox _txtProxyHost;
        private Label _lblPort;
        private NumericUpDown _numProxyPort;
        private Label _lblUser;
        private TextBox _txtProxyUser;
        private Label _lblPass;
        private TextBox _txtProxyPass;
        private ModernButton _btnTogglePass;
        private ModernButton _btnTestConn;
        private ModernButton _btnSaveCfg;
        private ModernButton _btnReloadCfg;
        private Panel _testResultPanel;
        private Label _lblTestResult;

        private ModernCardPanel _cardLaunch;
        private Label _lblCardLaunchTitle;
        private ModernToggleSwitch _chkBridgeEnabled;
        private Label _lblBridgePort;
        private NumericUpDown _numBridgePort;
        private ModernButton _btnToggleBridge;
        private ModernButton _btnCopyBridge;
        private Label _lblTargetMode;
        private ComboBox _cmbTargetMode;
        private Label _lblCustomExe;
        private TextBox _txtCustomExe;
        private ModernButton _btnBrowseExe;
        private ModernToggleSwitch _chkDisableQuic;
        private ModernToggleSwitch _chkInjectEnv;
        private Label _lblSysProxySec;
        private NumericUpDown _numSysProxySec;
        private Label _lblBypass;
        private TextBox _txtBypass;

        private ModernCardPanel _cardGuard;
        private Label _lblCardGuardTitle;
        private Label _lblClientStatus;
        private ModernToggleSwitch _chkKillSwitch;
        private ModernToggleSwitch _chkAutoFixToml;
        private ModernButton _btnToggleBreaker;
        private ModernButton _btnFixCodex;
        private ModernButton _btnTakeoverShortcuts;
        private ModernButton _btnRestoreAll;
        private ModernButton _btnOpenWizard;
        private ModernButton _btnOpenLogs;

        // Tab 1: Doctor
        private Panel _doctorPage;
        private Panel _doctorTopBar;
        private Label _lblDoctorTitle;
        private StatusPill _pillDoctorOverall;
        private ModernButton _btnRunDoctor;
        private ModernButton _btnDoctorFix;
        private FlowLayoutPanel _doctorCardsFlow;

        // Tab 2: Logs & Live Tunnel
        private Panel _logsPage;
        private ModernCardPanel _cardTunnel;
        private Label _lblTunnelTitle;
        private ModernButton _btnClearTunnel;
        private ModernButton _btnPauseTunnel;
        private ListView _lvTunnel;
        private ColumnHeader _colTime;
        private ColumnHeader _colProto;
        private ColumnHeader _colTarget;
        private ColumnHeader _colStatus;
        private ColumnHeader _colLatency;
        private ColumnHeader _colDetail;

        private ModernCardPanel _cardAppLogs;
        private Label _lblAppLogsTitle;
        private ModernButton _btnCopyLogs;
        private ModernButton _btnLogsOpenDir;
        private ModernButton _btnClearLogsView;
        private TextBox _txtAppLogs;

        // Status Bar
        private Panel _statusBar;
        private Label _lblStatusMessage;
        private Label _lblStatusConfigPath;

        public MainForm(bool autoLaunchOnStart, bool startMinimized)
        {
            _autoLaunchOnStart = autoLaunchOnStart;
            _startMinimized = startMinimized;
            _lastScannedProxies = new List<DetectedProxy>();
            _config = ConfigStore.Load();
            _themeMode = ThemePalette.ParseThemeMode(_config.theme);
            _palette = ThemePalette.FromMode(_themeMode);
            _isZh = I18n.ResolveIsChinese(_config.language);

            _bridge = new LocalBridgeServer(_config);
            _bridge.OnConnectionEvent += HandleBridgeConnectionEvent;
            AppLogger.OnLogLine += HandleAppLogLine;
            SystemEvents.UserPreferenceChanged += HandleSystemPreferenceChanged;

            InitializeIcons();
            InitializeUi();
            InitializeTray();
            InitializeTimers();

            LoadConfigIntoControls();
            LoadInitialLogs();
            ApplyTheme(_palette);
            ApplyLocalization();
            SwitchTab(0);
            RefreshClientInfoBanner();
        }

        private void InitializeIcons()
        {
            _iconActive = AppIconFactory.CreateStatusIcon(AppIconFactory.IconState.Active, 32);
            _iconStopped = AppIconFactory.CreateStatusIcon(AppIconFactory.IconState.Stopped, 32);
            _iconBroken = AppIconFactory.CreateStatusIcon(AppIconFactory.IconState.Broken, 32);
            Icon = _iconActive;
        }

        private void InitializeUi()
        {
            SuspendLayout();

            Text = "ChatGPT-proxy";
            Font = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Regular);
            _doctorCardTitleFont = new Font("Microsoft YaHei UI", 9.75f, FontStyle.Bold);
            _doctorCardDetailFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            _doctorCardSugFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Italic);
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimumSize = new Size(1020, 700);
            Size = new Size(1160, 800);
            StartPosition = FormStartPosition.CenterScreen;

            BuildHeaderPanel();
            BuildKillBanner();
            BuildKpiRow();
            BuildTabBar();

            _tabContentHost = new Panel();
            _tabContentHost.Dock = DockStyle.Fill;
            _tabContentHost.Padding = new Padding(16, 8, 16, 12);

            BuildOverviewPage();
            BuildDoctorPage();
            BuildLogsPage();

            _tabContentHost.Controls.Add(_overviewPage);
            _tabContentHost.Controls.Add(_doctorPage);
            _tabContentHost.Controls.Add(_logsPage);

            BuildStatusBar();

            // Dock ordering matters: add Fill last, Bottom before Top or careful reverse order
            Controls.Add(_tabContentHost);
            Controls.Add(_tabBarPanel);
            Controls.Add(_kpiRow);
            Controls.Add(_killBanner);
            Controls.Add(_headerPanel);
            Controls.Add(_statusBar);

            ResumeLayout(false);
        }

        private void BuildHeaderPanel()
        {
            _headerPanel = new Panel();
            _headerPanel.Dock = DockStyle.Top;
            _headerPanel.Height = 72;
            _headerPanel.Padding = new Padding(18, 12, 18, 10);

            _headerLogoBox = new PictureBox();
            _headerLogoBox.Size = new Size(36, 36);
            _headerLogoBox.Location = new Point(18, 18);
            _headerLogoBox.SizeMode = PictureBoxSizeMode.StretchImage;
            _headerLogoBox.Image = _iconActive.ToBitmap();

            _lblTitle = new Label();
            _lblTitle.AutoSize = true;
            _lblTitle.Font = new Font("Microsoft YaHei UI", 13.5f, FontStyle.Bold);
            _lblTitle.Location = new Point(64, 13);
            _primaryLabels.Add(_lblTitle);

            _lblSubtitle = new Label();
            _lblSubtitle.AutoSize = true;
            _lblSubtitle.Font = new Font("Microsoft YaHei UI", 8.75f, FontStyle.Regular);
            _lblSubtitle.Location = new Point(65, 40);
            _secondaryLabels.Add(_lblSubtitle);

            FlowLayoutPanel rightActions = new FlowLayoutPanel();
            rightActions.Dock = DockStyle.Right;
            rightActions.AutoSize = true;
            rightActions.FlowDirection = FlowDirection.RightToLeft;
            rightActions.WrapContents = false;
            rightActions.Padding = new Padding(0, 6, 0, 0);

            _btnLaunchChatGpt = CreateButton(ModernButtonKind.Primary, 200, 36);
            _btnLaunchChatGpt.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _btnLaunchChatGpt.Margin = new Padding(8, 0, 0, 0);
            _btnLaunchChatGpt.Click += delegate { HandleLaunchChatGptClick(); };

            _btnLoginWindow = CreateButton(ModernButtonKind.Secondary, 185, 36);
            _btnLoginWindow.Margin = new Padding(8, 0, 0, 0);
            _btnLoginWindow.Click += delegate { HandleLoginWindowClick(); };

            _cmbTheme = new ComboBox();
            _cmbTheme.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbTheme.Width = 96;
            _cmbTheme.Margin = new Padding(6, 5, 0, 0);
            _cmbTheme.SelectedIndexChanged += HandleThemeSelectionChanged;
            _inputControls.Add(_cmbTheme);

            _lblThemeCaption = new Label();
            _lblThemeCaption.AutoSize = true;
            _lblThemeCaption.Margin = new Padding(10, 9, 2, 0);
            _secondaryLabels.Add(_lblThemeCaption);

            _cmbLanguage = new ComboBox();
            _cmbLanguage.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbLanguage.Width = 92;
            _cmbLanguage.Margin = new Padding(6, 5, 0, 0);
            _cmbLanguage.SelectedIndexChanged += HandleLanguageSelectionChanged;
            _inputControls.Add(_cmbLanguage);

            _lblLangCaption = new Label();
            _lblLangCaption.AutoSize = true;
            _lblLangCaption.Margin = new Padding(8, 9, 2, 0);
            _secondaryLabels.Add(_lblLangCaption);

            rightActions.Controls.Add(_btnLaunchChatGpt);
            rightActions.Controls.Add(_btnLoginWindow);
            rightActions.Controls.Add(_cmbTheme);
            rightActions.Controls.Add(_lblThemeCaption);
            rightActions.Controls.Add(_cmbLanguage);
            rightActions.Controls.Add(_lblLangCaption);

            _headerPanel.Controls.Add(rightActions);
            _headerPanel.Controls.Add(_lblSubtitle);
            _headerPanel.Controls.Add(_lblTitle);
            _headerPanel.Controls.Add(_headerLogoBox);
        }

        private void BuildKillBanner()
        {
            _killBanner = new Panel();
            _killBanner.Dock = DockStyle.Top;
            _killBanner.Height = 44;
            _killBanner.Padding = new Padding(18, 6, 18, 6);
            _killBanner.Visible = false;

            _btnKillBannerReset = CreateButton(ModernButtonKind.Danger, 150, 30);
            _btnKillBannerReset.Dock = DockStyle.Right;
            _btnKillBannerReset.Click += delegate { HandleResetCircuitBreaker(); };

            FlowLayoutPanel textFlow = new FlowLayoutPanel();
            textFlow.Dock = DockStyle.Fill;
            textFlow.FlowDirection = FlowDirection.LeftToRight;
            textFlow.WrapContents = false;
            textFlow.Padding = new Padding(0, 6, 0, 0);

            _lblKillBannerTitle = new Label();
            _lblKillBannerTitle.AutoSize = true;
            _lblKillBannerTitle.Font = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Bold);

            _lblKillBannerDesc = new Label();
            _lblKillBannerDesc.AutoSize = true;
            _lblKillBannerDesc.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);

            textFlow.Controls.Add(_lblKillBannerTitle);
            textFlow.Controls.Add(_lblKillBannerDesc);

            _killBanner.Controls.Add(textFlow);
            _killBanner.Controls.Add(_btnKillBannerReset);
        }

        private void BuildKpiRow()
        {
            _kpiRow = new TableLayoutPanel();
            _kpiRow.Dock = DockStyle.Top;
            _kpiRow.Height = 96;
            _kpiRow.ColumnCount = 4;
            _kpiRow.RowCount = 1;
            _kpiRow.Padding = new Padding(16, 10, 16, 4);
            for (int i = 0; i < 4; i++)
            {
                _kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            }
            _kpiRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _kpiBridgeCard = CreateKpiCard(out _lblKpiBridgeTitle, out _lblKpiBridgeValue, out _lblKpiBridgeSub);
            _kpiConnCard = CreateKpiCard(out _lblKpiConnTitle, out _lblKpiConnValue, out _lblKpiConnSub);
            _kpiTrafficCard = CreateKpiCard(out _lblKpiTrafficTitle, out _lblKpiTrafficValue, out _lblKpiTrafficSub);
            _kpiGuardCard = CreateKpiCard(out _lblKpiGuardTitle, out _lblKpiGuardValue, out _lblKpiGuardSub);

            _kpiRow.Controls.Add(_kpiBridgeCard, 0, 0);
            _kpiRow.Controls.Add(_kpiConnCard, 1, 0);
            _kpiRow.Controls.Add(_kpiTrafficCard, 2, 0);
            _kpiRow.Controls.Add(_kpiGuardCard, 3, 0);
        }

        private ModernCardPanel CreateKpiCard(out Label lblTitle, out Label lblVal, out Label lblSub)
        {
            ModernCardPanel card = new ModernCardPanel();
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(4);
            card.Padding = new Padding(12, 8, 12, 8);
            card.ShowLeftAccent = true;
            _allCards.Add(card);

            lblTitle = new Label();
            lblTitle.AutoSize = true;
            lblTitle.Font = new Font("Microsoft YaHei UI", 8.25f, FontStyle.Regular);
            lblTitle.Location = new Point(14, 8);
            _secondaryLabels.Add(lblTitle);

            lblVal = new Label();
            lblVal.AutoSize = true;
            lblVal.Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold);
            lblVal.Location = new Point(14, 28);
            _primaryLabels.Add(lblVal);

            lblSub = new Label();
            lblSub.AutoSize = true;
            lblSub.Font = new Font("Microsoft YaHei UI", 8f, FontStyle.Regular);
            lblSub.Location = new Point(14, 54);
            _secondaryLabels.Add(lblSub);

            card.Controls.Add(lblTitle);
            card.Controls.Add(lblVal);
            card.Controls.Add(lblSub);
            return card;
        }

        private void BuildTabBar()
        {
            _tabBarPanel = new Panel();
            _tabBarPanel.Dock = DockStyle.Top;
            _tabBarPanel.Height = 46;
            _tabBarPanel.Padding = new Padding(20, 6, 20, 4);

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.LeftToRight;
            flow.WrapContents = false;

            _btnTabOverview = CreateButton(ModernButtonKind.Primary, 148, 34);
            _btnTabOverview.Margin = new Padding(0, 0, 8, 0);
            _btnTabOverview.Click += delegate { SwitchTab(0); };

            _btnTabDoctor = CreateButton(ModernButtonKind.Secondary, 165, 34);
            _btnTabDoctor.Margin = new Padding(0, 0, 8, 0);
            _btnTabDoctor.Click += delegate
            {
                SwitchTab(1);
                if (_lastDoctorReport == null && !_isRunningDoctor)
                {
                    RunDoctorAsync(false);
                }
            };

            _btnTabLogs = CreateButton(ModernButtonKind.Secondary, 165, 34);
            _btnTabLogs.Margin = new Padding(0, 0, 8, 0);
            _btnTabLogs.Click += delegate { SwitchTab(2); };

            flow.Controls.Add(_btnTabOverview);
            flow.Controls.Add(_btnTabDoctor);
            flow.Controls.Add(_btnTabLogs);
            _tabBarPanel.Controls.Add(flow);
        }

        private void BuildOverviewPage()
        {
            _overviewPage = new Panel();
            _overviewPage.Dock = DockStyle.Fill;
            _overviewPage.AutoScroll = true;

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Top;
            grid.AutoSize = true;
            grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grid.ColumnCount = 2;
            grid.RowCount = 2;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Left Card: Proxy Config & Port Scanner
            _cardProxy = new ModernCardPanel();
            _cardProxy.Dock = DockStyle.Fill;
            _cardProxy.Margin = new Padding(4, 4, 8, 8);
            _cardProxy.Padding = new Padding(16);
            _cardProxy.MinimumSize = new Size(420, 480);
            _allCards.Add(_cardProxy);

            int y = 14;
            _lblCardProxyTitle = CreateSectionTitle(_cardProxy, 16, y);
            y += 32;

            _chkProxyEnabled = CreateSwitch(_cardProxy, 16, y, 420);
            _chkProxyEnabled.CheckedChanged += delegate { OnConfigToggleOrInputChanged(true); };
            y += 34;

            _lblScanCaption = CreateLabel(_cardProxy, 16, y + 4, false);
            _btnScanPorts = CreateButton(ModernButtonKind.Secondary, 136, 30);
            _btnScanPorts.Location = new Point(320, y);
            _btnScanPorts.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnScanPorts.Click += delegate { RunPortScanAsync(); };
            _cardProxy.Controls.Add(_btnScanPorts);
            y += 34;

            _cmbScannedProxies = new ComboBox();
            _cmbScannedProxies.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbScannedProxies.Location = new Point(16, y);
            _cmbScannedProxies.Size = new Size(440, 28);
            _cmbScannedProxies.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cmbScannedProxies.SelectedIndexChanged += HandleScannedProxySelected;
            _cardProxy.Controls.Add(_cmbScannedProxies);
            _inputControls.Add(_cmbScannedProxies);
            y += 36;

            _lblProto = CreateLabel(_cardProxy, 16, y, false);
            _lblHost = CreateLabel(_cardProxy, 140, y, false);
            _lblPort = CreateLabel(_cardProxy, 355, y, false);
            _lblPort.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            y += 22;

            _cmbProxyType = new ComboBox();
            _cmbProxyType.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbProxyType.Items.AddRange(new object[] { "http", "socks5", "direct" });
            _cmbProxyType.Location = new Point(16, y);
            _cmbProxyType.Size = new Size(112, 28);
            _cmbProxyType.SelectedIndexChanged += delegate { OnConfigToggleOrInputChanged(false); };
            _cardProxy.Controls.Add(_cmbProxyType);
            _inputControls.Add(_cmbProxyType);

            _txtProxyHost = new TextBox();
            _txtProxyHost.Location = new Point(140, y);
            _txtProxyHost.Size = new Size(204, 26);
            _txtProxyHost.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cardProxy.Controls.Add(_txtProxyHost);
            _inputControls.Add(_txtProxyHost);

            _numProxyPort = new NumericUpDown();
            _numProxyPort.Minimum = 1;
            _numProxyPort.Maximum = 65535;
            _numProxyPort.Value = 7897;
            _numProxyPort.Location = new Point(355, y);
            _numProxyPort.Size = new Size(101, 26);
            _numProxyPort.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _cardProxy.Controls.Add(_numProxyPort);
            _inputControls.Add(_numProxyPort);
            y += 38;

            _lblUser = CreateLabel(_cardProxy, 16, y, false);
            _lblPass = CreateLabel(_cardProxy, 224, y, false);
            y += 22;

            _txtProxyUser = new TextBox();
            _txtProxyUser.Location = new Point(16, y);
            _txtProxyUser.Size = new Size(196, 26);
            _cardProxy.Controls.Add(_txtProxyUser);
            _inputControls.Add(_txtProxyUser);

            _txtProxyPass = new TextBox();
            _txtProxyPass.UseSystemPasswordChar = true;
            _txtProxyPass.Location = new Point(224, y);
            _txtProxyPass.Size = new Size(160, 26);
            _txtProxyPass.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cardProxy.Controls.Add(_txtProxyPass);
            _inputControls.Add(_txtProxyPass);

            _btnTogglePass = CreateButton(ModernButtonKind.Secondary, 64, 27);
            _btnTogglePass.Location = new Point(392, y - 1);
            _btnTogglePass.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnTogglePass.Click += delegate
            {
                _passwordVisible = !_passwordVisible;
                _txtProxyPass.UseSystemPasswordChar = !_passwordVisible;
                _btnTogglePass.Text = I18n.Get(_isZh, _passwordVisible ? "btn_hide_pwd" : "btn_show_pwd");
            };
            _cardProxy.Controls.Add(_btnTogglePass);
            y += 42;

            FlowLayoutPanel proxyBtnFlow = new FlowLayoutPanel();
            proxyBtnFlow.Location = new Point(14, y);
            proxyBtnFlow.Size = new Size(444, 40);
            proxyBtnFlow.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            proxyBtnFlow.WrapContents = true;

            _btnTestConn = CreateButton(ModernButtonKind.Primary, 214, 34);
            _btnTestConn.Margin = new Padding(0, 0, 8, 6);
            _btnTestConn.Click += delegate { RunConnectivityTestAsync(); };

            _btnSaveCfg = CreateButton(ModernButtonKind.Secondary, 110, 34);
            _btnSaveCfg.Margin = new Padding(0, 0, 8, 6);
            _btnSaveCfg.Click += delegate { SaveCurrentFormConfig(true); };

            _btnReloadCfg = CreateButton(ModernButtonKind.Secondary, 100, 34);
            _btnReloadCfg.Margin = new Padding(0, 0, 0, 6);
            _btnReloadCfg.Click += delegate
            {
                _config = ConfigStore.Load();
                LoadConfigIntoControls();
                SetStatusMessage(I18n.Get(_isZh, "status_ready"));
            };

            proxyBtnFlow.Controls.Add(_btnTestConn);
            proxyBtnFlow.Controls.Add(_btnSaveCfg);
            proxyBtnFlow.Controls.Add(_btnReloadCfg);
            _cardProxy.Controls.Add(proxyBtnFlow);
            y += 46;

            _testResultPanel = new Panel();
            _testResultPanel.Location = new Point(16, y);
            _testResultPanel.Size = new Size(440, 64);
            _testResultPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _testResultPanel.Padding = new Padding(10, 8, 10, 8);

            _lblTestResult = new Label();
            _lblTestResult.Dock = DockStyle.Fill;
            _lblTestResult.Font = new Font("Microsoft YaHei UI", 8.75f, FontStyle.Regular);
            _testResultPanel.Controls.Add(_lblTestResult);
            _cardProxy.Controls.Add(_testResultPanel);

            // Right Top Card: Bridge & Launch Options
            _cardLaunch = new ModernCardPanel();
            _cardLaunch.Dock = DockStyle.Fill;
            _cardLaunch.Margin = new Padding(8, 4, 4, 8);
            _cardLaunch.Padding = new Padding(16);
            _cardLaunch.MinimumSize = new Size(420, 310);
            _allCards.Add(_cardLaunch);

            int ly = 14;
            _lblCardLaunchTitle = CreateSectionTitle(_cardLaunch, 16, ly);
            ly += 30;

            _chkBridgeEnabled = CreateSwitch(_cardLaunch, 16, ly, 440);
            _chkBridgeEnabled.CheckedChanged += delegate { OnConfigToggleOrInputChanged(false); };
            ly += 32;

            _lblBridgePort = CreateLabel(_cardLaunch, 16, ly + 5, false);
            _numBridgePort = new NumericUpDown();
            _numBridgePort.Minimum = 0;
            _numBridgePort.Maximum = 65535;
            _numBridgePort.Location = new Point(185, ly + 2);
            _numBridgePort.Size = new Size(80, 26);
            _cardLaunch.Controls.Add(_numBridgePort);
            _inputControls.Add(_numBridgePort);

            _btnToggleBridge = CreateButton(ModernButtonKind.Secondary, 100, 30);
            _btnToggleBridge.Location = new Point(272, ly);
            _btnToggleBridge.Click += delegate { HandleToggleBridge(); };
            _cardLaunch.Controls.Add(_btnToggleBridge);

            _btnCopyBridge = CreateButton(ModernButtonKind.Secondary, 90, 30);
            _btnCopyBridge.Location = new Point(378, ly);
            _btnCopyBridge.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnCopyBridge.Click += delegate { HandleCopyBridgeAddress(); };
            _cardLaunch.Controls.Add(_btnCopyBridge);
            ly += 36;

            _lblTargetMode = CreateLabel(_cardLaunch, 16, ly + 5, false);
            _cmbTargetMode = new ComboBox();
            _cmbTargetMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbTargetMode.Location = new Point(136, ly + 2);
            _cmbTargetMode.Size = new Size(332, 28);
            _cmbTargetMode.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cardLaunch.Controls.Add(_cmbTargetMode);
            _inputControls.Add(_cmbTargetMode);
            ly += 34;

            _lblCustomExe = CreateLabel(_cardLaunch, 16, ly + 5, false);
            _txtCustomExe = new TextBox();
            _txtCustomExe.Location = new Point(136, ly + 2);
            _txtCustomExe.Size = new Size(242, 26);
            _txtCustomExe.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cardLaunch.Controls.Add(_txtCustomExe);
            _inputControls.Add(_txtCustomExe);

            _btnBrowseExe = CreateButton(ModernButtonKind.Secondary, 82, 28);
            _btnBrowseExe.Location = new Point(386, ly + 1);
            _btnBrowseExe.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnBrowseExe.Click += delegate { HandleBrowseCustomExe(); };
            _cardLaunch.Controls.Add(_btnBrowseExe);
            ly += 34;

            _chkDisableQuic = CreateSwitch(_cardLaunch, 16, ly, 440);
            ly += 28;
            _chkInjectEnv = CreateSwitch(_cardLaunch, 16, ly, 440);
            ly += 32;

            _lblSysProxySec = CreateLabel(_cardLaunch, 16, ly + 4, false);
            _numSysProxySec = new NumericUpDown();
            _numSysProxySec.Minimum = 5;
            _numSysProxySec.Maximum = 3600;
            _numSysProxySec.Value = 20;
            _numSysProxySec.Location = new Point(195, ly + 2);
            _numSysProxySec.Size = new Size(76, 26);
            _cardLaunch.Controls.Add(_numSysProxySec);
            _inputControls.Add(_numSysProxySec);
            ly += 32;

            _lblBypass = CreateLabel(_cardLaunch, 16, ly + 4, false);
            _txtBypass = new TextBox();
            _txtBypass.Location = new Point(136, ly + 2);
            _txtBypass.Size = new Size(332, 26);
            _txtBypass.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cardLaunch.Controls.Add(_txtBypass);
            _inputControls.Add(_txtBypass);

            // Bottom Spanning Card (or Right Bottom): Guard & Maintenance
            _cardGuard = new ModernCardPanel();
            _cardGuard.Dock = DockStyle.Fill;
            _cardGuard.Margin = new Padding(8, 4, 4, 8);
            _cardGuard.Padding = new Padding(16);
            _cardGuard.MinimumSize = new Size(420, 210);
            _allCards.Add(_cardGuard);

            int gy = 14;
            _lblCardGuardTitle = CreateSectionTitle(_cardGuard, 16, gy);
            gy += 28;

            _lblClientStatus = CreateLabel(_cardGuard, 16, gy, true);
            _lblClientStatus.MaximumSize = new Size(450, 0);
            gy += 26;

            _chkKillSwitch = CreateSwitch(_cardGuard, 16, gy, 440);
            _chkKillSwitch.CheckedChanged += delegate { OnKillSwitchToggled(); };
            gy += 28;

            _chkAutoFixToml = CreateSwitch(_cardGuard, 16, gy, 440);
            gy += 34;

            FlowLayoutPanel guardBtnFlow = new FlowLayoutPanel();
            guardBtnFlow.Location = new Point(14, gy);
            guardBtnFlow.Size = new Size(456, 118);
            guardBtnFlow.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            guardBtnFlow.WrapContents = true;

            _btnFixCodex = CreateButton(ModernButtonKind.Primary, 216, 33);
            _btnFixCodex.Margin = new Padding(0, 0, 8, 6);
            _btnFixCodex.Click += delegate { HandleFixCodexClick(); };

            _btnToggleBreaker = CreateButton(ModernButtonKind.Warning, 216, 33);
            _btnToggleBreaker.Margin = new Padding(0, 0, 0, 6);
            _btnToggleBreaker.Click += delegate { HandleToggleManualCircuitBreaker(); };

            _btnTakeoverShortcuts = CreateButton(ModernButtonKind.Secondary, 216, 33);
            _btnTakeoverShortcuts.Margin = new Padding(0, 0, 8, 6);
            _btnTakeoverShortcuts.Click += delegate { HandleTakeOverShortcutsClick(); };

            _btnRestoreAll = CreateButton(ModernButtonKind.Danger, 216, 33);
            _btnRestoreAll.Margin = new Padding(0, 0, 0, 6);
            _btnRestoreAll.Click += delegate { HandleRestoreAllClick(); };

            _btnOpenWizard = CreateButton(ModernButtonKind.Secondary, 216, 33);
            _btnOpenWizard.Margin = new Padding(0, 0, 8, 0);
            _btnOpenWizard.Click += delegate { HandleOpenOfflineWizard(); };

            _btnOpenLogs = CreateButton(ModernButtonKind.Secondary, 216, 33);
            _btnOpenLogs.Margin = new Padding(0, 0, 0, 0);
            _btnOpenLogs.Click += delegate { HandleOpenLogsDir(); };

            guardBtnFlow.Controls.Add(_btnFixCodex);
            guardBtnFlow.Controls.Add(_btnToggleBreaker);
            guardBtnFlow.Controls.Add(_btnTakeoverShortcuts);
            guardBtnFlow.Controls.Add(_btnRestoreAll);
            guardBtnFlow.Controls.Add(_btnOpenWizard);
            guardBtnFlow.Controls.Add(_btnOpenLogs);
            _cardGuard.Controls.Add(guardBtnFlow);

            grid.Controls.Add(_cardProxy, 0, 0);
            grid.SetRowSpan(_cardProxy, 2);
            grid.Controls.Add(_cardLaunch, 1, 0);
            grid.Controls.Add(_cardGuard, 1, 1);

            _overviewPage.Controls.Add(grid);
        }

        private void BuildDoctorPage()
        {
            _doctorPage = new Panel();
            _doctorPage.Dock = DockStyle.Fill;
            _doctorPage.Visible = false;

            _doctorTopBar = new Panel();
            _doctorTopBar.Dock = DockStyle.Top;
            _doctorTopBar.Height = 52;
            _doctorTopBar.Padding = new Padding(6, 8, 6, 8);

            _lblDoctorTitle = new Label();
            _lblDoctorTitle.AutoSize = true;
            _lblDoctorTitle.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
            _lblDoctorTitle.Location = new Point(6, 13);
            _primaryLabels.Add(_lblDoctorTitle);

            _pillDoctorOverall = new StatusPill();
            _pillDoctorOverall.Location = new Point(380, 12);
            _pillDoctorOverall.Size = new Size(146, 26);

            _btnDoctorFix = CreateButton(ModernButtonKind.Primary, 148, 34);
            _btnDoctorFix.Dock = DockStyle.Right;
            _btnDoctorFix.Click += delegate { RunDoctorAsync(true); };

            Panel spacer = new Panel();
            spacer.Dock = DockStyle.Right;
            spacer.Width = 10;

            _btnRunDoctor = CreateButton(ModernButtonKind.Secondary, 152, 34);
            _btnRunDoctor.Dock = DockStyle.Right;
            _btnRunDoctor.Click += delegate { RunDoctorAsync(false); };

            _doctorTopBar.Controls.Add(_lblDoctorTitle);
            _doctorTopBar.Controls.Add(_pillDoctorOverall);
            _doctorTopBar.Controls.Add(_btnRunDoctor);
            _doctorTopBar.Controls.Add(spacer);
            _doctorTopBar.Controls.Add(_btnDoctorFix);

            _doctorCardsFlow = new FlowLayoutPanel();
            _doctorCardsFlow.Dock = DockStyle.Fill;
            _doctorCardsFlow.FlowDirection = FlowDirection.TopDown;
            _doctorCardsFlow.WrapContents = false;
            _doctorCardsFlow.AutoScroll = true;
            _doctorCardsFlow.Padding = new Padding(4);
            _doctorCardsFlow.SizeChanged += delegate { ResizeDoctorCards(); };

            _doctorPage.Controls.Add(_doctorCardsFlow);
            _doctorPage.Controls.Add(_doctorTopBar);
        }

        private void BuildLogsPage()
        {
            _logsPage = new Panel();
            _logsPage.Dock = DockStyle.Fill;
            _logsPage.Visible = false;

            TableLayoutPanel split = new TableLayoutPanel();
            split.Dock = DockStyle.Fill;
            split.ColumnCount = 1;
            split.RowCount = 2;
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 52f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 48f));

            // Top: Tunnel Events
            _cardTunnel = new ModernCardPanel();
            _cardTunnel.Dock = DockStyle.Fill;
            _cardTunnel.Margin = new Padding(4, 4, 4, 6);
            _cardTunnel.Padding = new Padding(14);
            _allCards.Add(_cardTunnel);

            Panel tunnelBar = new Panel();
            tunnelBar.Dock = DockStyle.Top;
            tunnelBar.Height = 36;

            _lblTunnelTitle = new Label();
            _lblTunnelTitle.AutoSize = true;
            _lblTunnelTitle.Font = new Font("Microsoft YaHei UI", 10.25f, FontStyle.Bold);
            _lblTunnelTitle.Location = new Point(0, 6);
            _primaryLabels.Add(_lblTunnelTitle);

            _btnClearTunnel = CreateButton(ModernButtonKind.Secondary, 118, 28);
            _btnClearTunnel.Dock = DockStyle.Right;
            _btnClearTunnel.Click += delegate { _lvTunnel.Items.Clear(); };

            Panel tSpace = new Panel();
            tSpace.Dock = DockStyle.Right;
            tSpace.Width = 8;

            _btnPauseTunnel = CreateButton(ModernButtonKind.Secondary, 130, 28);
            _btnPauseTunnel.Dock = DockStyle.Right;
            _btnPauseTunnel.Click += delegate
            {
                _pauseTunnelScroll = !_pauseTunnelScroll;
                _btnPauseTunnel.Text = I18n.Get(_isZh, _pauseTunnelScroll ? "btn_resume_scroll" : "btn_pause_scroll");
            };

            tunnelBar.Controls.Add(_lblTunnelTitle);
            tunnelBar.Controls.Add(_btnPauseTunnel);
            tunnelBar.Controls.Add(tSpace);
            tunnelBar.Controls.Add(_btnClearTunnel);

            _lvTunnel = new ListView();
            _lvTunnel.Dock = DockStyle.Fill;
            _lvTunnel.View = View.Details;
            _lvTunnel.FullRowSelect = true;
            _lvTunnel.GridLines = true;
            _lvTunnel.BorderStyle = BorderStyle.FixedSingle;
            EnableListViewDoubleBuffer(_lvTunnel);

            _colTime = new ColumnHeader();
            _colTime.Width = 84;
            _colProto = new ColumnHeader();
            _colProto.Width = 118;
            _colTarget = new ColumnHeader();
            _colTarget.Width = 220;
            _colStatus = new ColumnHeader();
            _colStatus.Width = 148;
            _colLatency = new ColumnHeader();
            _colLatency.Width = 76;
            _colDetail = new ColumnHeader();
            _colDetail.Width = 380;

            _lvTunnel.Columns.AddRange(new ColumnHeader[]
            {
                _colTime, _colProto, _colTarget, _colStatus, _colLatency, _colDetail
            });

            _cardTunnel.Controls.Add(_lvTunnel);
            _cardTunnel.Controls.Add(tunnelBar);

            // Bottom: App Logs
            _cardAppLogs = new ModernCardPanel();
            _cardAppLogs.Dock = DockStyle.Fill;
            _cardAppLogs.Margin = new Padding(4, 6, 4, 4);
            _cardAppLogs.Padding = new Padding(14);
            _allCards.Add(_cardAppLogs);

            Panel appLogBar = new Panel();
            appLogBar.Dock = DockStyle.Top;
            appLogBar.Height = 36;

            _lblAppLogsTitle = new Label();
            _lblAppLogsTitle.AutoSize = true;
            _lblAppLogsTitle.Font = new Font("Microsoft YaHei UI", 10.25f, FontStyle.Bold);
            _lblAppLogsTitle.Location = new Point(0, 6);
            _primaryLabels.Add(_lblAppLogsTitle);

            _btnCopyLogs = CreateButton(ModernButtonKind.Primary, 140, 28);
            _btnCopyLogs.Dock = DockStyle.Right;
            _btnCopyLogs.Click += delegate { HandleCopyRedactedLogs(); };

            Panel lSpace1 = new Panel();
            lSpace1.Dock = DockStyle.Right;
            lSpace1.Width = 8;

            _btnLogsOpenDir = CreateButton(ModernButtonKind.Secondary, 128, 28);
            _btnLogsOpenDir.Dock = DockStyle.Right;
            _btnLogsOpenDir.Click += delegate { HandleOpenLogsDir(); };

            Panel lSpace2 = new Panel();
            lSpace2.Dock = DockStyle.Right;
            lSpace2.Width = 8;

            _btnClearLogsView = CreateButton(ModernButtonKind.Secondary, 110, 28);
            _btnClearLogsView.Dock = DockStyle.Right;
            _btnClearLogsView.Click += delegate { _txtAppLogs.Clear(); };

            appLogBar.Controls.Add(_lblAppLogsTitle);
            appLogBar.Controls.Add(_btnClearLogsView);
            appLogBar.Controls.Add(lSpace2);
            appLogBar.Controls.Add(_btnLogsOpenDir);
            appLogBar.Controls.Add(lSpace1);
            appLogBar.Controls.Add(_btnCopyLogs);

            _txtAppLogs = new TextBox();
            _txtAppLogs.Dock = DockStyle.Fill;
            _txtAppLogs.Multiline = true;
            _txtAppLogs.ReadOnly = true;
            _txtAppLogs.ScrollBars = ScrollBars.Both;
            _txtAppLogs.WordWrap = false;
            _txtAppLogs.Font = new Font("Consolas", 9.25f, FontStyle.Regular);
            _txtAppLogs.BorderStyle = BorderStyle.None;

            _cardAppLogs.Controls.Add(_txtAppLogs);
            _cardAppLogs.Controls.Add(appLogBar);

            split.Controls.Add(_cardTunnel, 0, 0);
            split.Controls.Add(_cardAppLogs, 0, 1);
            _logsPage.Controls.Add(split);
        }

        private void BuildStatusBar()
        {
            _statusBar = new Panel();
            _statusBar.Dock = DockStyle.Bottom;
            _statusBar.Height = 28;
            _statusBar.Padding = new Padding(18, 5, 18, 4);

            _lblStatusMessage = new Label();
            _lblStatusMessage.Dock = DockStyle.Left;
            _lblStatusMessage.AutoSize = true;
            _secondaryLabels.Add(_lblStatusMessage);

            _lblStatusConfigPath = new Label();
            _lblStatusConfigPath.Dock = DockStyle.Right;
            _lblStatusConfigPath.AutoSize = true;
            _secondaryLabels.Add(_lblStatusConfigPath);

            _statusBar.Controls.Add(_lblStatusConfigPath);
            _statusBar.Controls.Add(_lblStatusMessage);
        }

        private void InitializeTray()
        {
            _trayMenu = new ContextMenuStrip();
            _trayShowItem = new ToolStripMenuItem();
            _trayShowItem.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            _trayShowItem.Click += delegate { RestoreFromTray(); };

            _trayLaunchItem = new ToolStripMenuItem();
            _trayLaunchItem.Click += delegate { HandleLaunchChatGptClick(); };

            _trayBridgeItem = new ToolStripMenuItem();
            _trayBridgeItem.Click += delegate { HandleToggleBridge(); };

            _trayLoginItem = new ToolStripMenuItem();
            _trayLoginItem.Click += delegate { HandleLoginWindowClick(); };

            _trayKillSwitchItem = new ToolStripMenuItem();
            _trayKillSwitchItem.CheckOnClick = true;
            _trayKillSwitchItem.Click += delegate
            {
                _chkKillSwitch.Checked = _trayKillSwitchItem.Checked;
            };

            _trayLogsItem = new ToolStripMenuItem();
            _trayLogsItem.Click += delegate { HandleOpenLogsDir(); };

            _trayExitItem = new ToolStripMenuItem();
            _trayExitItem.Click += delegate { ExitApplicationCleanly(); };

            _trayMenu.Items.AddRange(new ToolStripItem[]
            {
                _trayShowItem,
                new ToolStripSeparator(),
                _trayLaunchItem,
                _trayBridgeItem,
                _trayLoginItem,
                _trayKillSwitchItem,
                new ToolStripSeparator(),
                _trayLogsItem,
                _trayExitItem
            });

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _iconActive;
            _trayIcon.Text = "ChatGPT-proxy";
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        private void InitializeTimers()
        {
            _statsTimer = new Timer();
            _statsTimer.Interval = 1000;
            _statsTimer.Tick += delegate { RefreshLiveStats(); };
            _statsTimer.Start();

            _loginTimer = new Timer();
            _loginTimer.Interval = 1000;
            _loginTimer.Tick += delegate { HandleLoginTimerTick(); };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ThemePalette.ApplyWindowDarkTitleBar(Handle, _palette.IsDark);

            if (_config.bridge.enabled)
            {
                StartBridgeSafely();
            }
            RefreshLiveStats();

            if (_autoLaunchOnStart)
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    if (HandleLaunchChatGptClick())
                    {
                        MinimizeToTray();
                    }
                }));
            }
            else if (_startMinimized)
            {
                BeginInvoke(new MethodInvoker(delegate { MinimizeToTray(); }));
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                MinimizeToTray();
                return;
            }

            CleanupOnShutdown();
            base.OnFormClosing(e);
        }

        private void CleanupOnShutdown()
        {
            try { _bridge.OnConnectionEvent -= HandleBridgeConnectionEvent; } catch (Exception) { }
            try { AppLogger.OnLogLine -= HandleAppLogLine; } catch (Exception) { }
            try { SystemEvents.UserPreferenceChanged -= HandleSystemPreferenceChanged; } catch (Exception) { }

            if (_statsTimer != null)
            {
                _statsTimer.Stop();
                _statsTimer.Dispose();
            }
            if (_loginTimer != null)
            {
                _loginTimer.Stop();
                _loginTimer.Dispose();
            }

            try
            {
                TempSystemProxyGuard.RestoreIfBackedUp();
            }
            catch (Exception)
            {
            }

            try
            {
                _bridge.Stop();
                _bridge.Dispose();
            }
            catch (Exception)
            {
            }

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            if (_headerLogoBox != null && _headerLogoBox.Image != null)
            {
                Image oldImg = _headerLogoBox.Image;
                _headerLogoBox.Image = null;
                oldImg.Dispose();
            }
            if (_doctorCardTitleFont != null) { _doctorCardTitleFont.Dispose(); _doctorCardTitleFont = null; }
            if (_doctorCardDetailFont != null) { _doctorCardDetailFont.Dispose(); _doctorCardDetailFont = null; }
            if (_doctorCardSugFont != null) { _doctorCardSugFont.Dispose(); _doctorCardSugFont = null; }
            if (_iconActive != null) _iconActive.Dispose();
            if (_iconStopped != null) _iconStopped.Dispose();
            if (_iconBroken != null) _iconBroken.Dispose();
        }

        public void ExitApplicationCleanly()
        {
            _allowExit = true;
            Close();
        }

        public void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            ShowInTaskbar = true;
            Activate();
        }

        public void TriggerLaunchFromExternalWakeup()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    if (!IsDisposed)
                    {
                        HandleLaunchChatGptClick();
                    }
                }));
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void MinimizeToTray()
        {
            Hide();
            ShowInTaskbar = false;
            if (!_minimizedTipShown && _trayIcon != null)
            {
                _minimizedTipShown = true;
                _trayIcon.ShowBalloonTip(
                    2500,
                    I18n.Get(_isZh, "tray_minimized_title"),
                    I18n.Get(_isZh, "tray_minimized_body"),
                    ToolTipIcon.Info);
            }
        }

        private void LoadConfigIntoControls()
        {
            _suppressUiEvents = true;
            try
            {
                _config.Normalize();
                _chkProxyEnabled.SetCheckedSilent(_config.proxy.enabled);
                _cmbProxyType.SelectedItem = _config.proxy.type;
                if (_cmbProxyType.SelectedIndex < 0) _cmbProxyType.SelectedIndex = 0;
                _txtProxyHost.Text = _config.proxy.host;
                _numProxyPort.Value = ClampNumeric(_numProxyPort, _config.proxy.port);
                _txtProxyUser.Text = _config.proxy.username ?? "";
                _txtProxyPass.Text = _config.proxy.password ?? "";

                _chkBridgeEnabled.SetCheckedSilent(_config.bridge.enabled);
                _numBridgePort.Value = ClampNumeric(_numBridgePort, _config.bridge.listen_port);

                SetTargetModeComboSelection(_config.launch.target_mode);
                _txtCustomExe.Text = _config.launch.custom_exe_path ?? "";
                _chkDisableQuic.SetCheckedSilent(_config.launch.disable_quic);
                _chkInjectEnv.SetCheckedSilent(_config.launch.inject_env);
                _numSysProxySec.Value = ClampNumeric(_numSysProxySec, _config.launch.temp_sys_proxy_seconds);
                _txtBypass.Text = _config.launch.bypass_list != null
                    ? string.Join(", ", _config.launch.bypass_list.ToArray())
                    : "localhost, 127.0.0.1, ::1";

                _chkKillSwitch.SetCheckedSilent(_config.guard.kill_switch);
                _chkAutoFixToml.SetCheckedSilent(_config.guard.auto_fix_codex_toml);
                if (_trayKillSwitchItem != null)
                {
                    _trayKillSwitchItem.Checked = _config.guard.kill_switch;
                }

                _lblStatusConfigPath.Text = ConfigStore.GetConfigPath();
            }
            finally
            {
                _suppressUiEvents = false;
            }
        }

        private ProxyConfig BuildConfigFromControls()
        {
            ProxyConfig cfg = ConfigStore.Load();
            cfg.theme = ThemePalette.ToConfigString(_themeMode);
            cfg.language = GetSelectedLanguageConfig();

            cfg.proxy.enabled = _chkProxyEnabled.Checked;
            cfg.proxy.type = _cmbProxyType.SelectedItem != null ? _cmbProxyType.SelectedItem.ToString() : "http";
            cfg.proxy.host = (_txtProxyHost.Text ?? "").Trim();
            cfg.proxy.port = (int)_numProxyPort.Value;
            cfg.proxy.username = _txtProxyUser.Text ?? "";
            cfg.proxy.password = _txtProxyPass.Text ?? "";

            cfg.bridge.enabled = _chkBridgeEnabled.Checked;
            cfg.bridge.listen_port = (int)_numBridgePort.Value;

            cfg.launch.target_mode = GetSelectedTargetModeConfig();
            cfg.launch.custom_exe_path = (_txtCustomExe.Text ?? "").Trim();
            cfg.launch.disable_quic = _chkDisableQuic.Checked;
            cfg.launch.inject_env = _chkInjectEnv.Checked;
            cfg.launch.temp_sys_proxy_seconds = (int)_numSysProxySec.Value;
            cfg.launch.bypass_list = ParseBypassList(_txtBypass.Text);

            cfg.guard.kill_switch = _chkKillSwitch.Checked;
            cfg.guard.auto_fix_codex_toml = _chkAutoFixToml.Checked;

            cfg.Normalize();
            return cfg;
        }

        private bool SaveCurrentFormConfig(bool showStatus)
        {
            try
            {
                _config = BuildConfigFromControls();
                ConfigStore.Save(_config);
                _bridge.UpdateConfig(_config);
                if (_trayKillSwitchItem != null)
                {
                    _trayKillSwitchItem.Checked = _config.guard.kill_switch;
                }
                if (showStatus)
                {
                    SetStatusMessage(I18n.Get(_isZh, "msg_saved"));
                }
                RefreshLiveStats();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, I18n.Get(_isZh, "msg_error_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void OnConfigToggleOrInputChanged(bool saveImmediately)
        {
            if (_suppressUiEvents) return;
            _config = BuildConfigFromControls();
            _bridge.UpdateConfig(_config);
            if (saveImmediately)
            {
                try { ConfigStore.Save(_config); } catch (Exception) { }
            }
            RefreshLiveStats();
        }

        private void OnKillSwitchToggled()
        {
            if (_suppressUiEvents) return;
            bool ks = _chkKillSwitch.Checked;
            _config = BuildConfigFromControls();
            _config.guard.kill_switch = ks;
            _bridge.SetKillSwitch(ks);
            try { ConfigStore.Save(_config); } catch (Exception) { }
            if (_trayKillSwitchItem != null)
            {
                _trayKillSwitchItem.Checked = ks;
            }
            RefreshLiveStats();
        }

        private void StartBridgeSafely()
        {
            try
            {
                if (!_bridge.IsRunning)
                {
                    _bridge.UpdateConfig(_config);
                    _bridge.Start(_config.bridge.listen_host, _config.bridge.listen_port);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("GUI", "启动本地代理桥失败: " + ex.Message);
                SetStatusMessage("Bridge error: " + ex.Message);
            }
        }

        private void HandleToggleBridge()
        {
            if (_bridge.IsRunning)
            {
                _bridge.Stop();
            }
            else
            {
                _config = BuildConfigFromControls();
                StartBridgeSafely();
            }
            RefreshLiveStats();
        }

        private void HandleCopyBridgeAddress()
        {
            if (!_bridge.IsRunning)
            {
                StartBridgeSafely();
            }
            if (_bridge.IsRunning)
            {
                string addr = string.Format("http://{0}:{1}", _config.bridge.listen_host, _bridge.ListenPort);
                if (TrySetClipboardText(addr))
                {
                    SetStatusMessage(addr + " - " + I18n.Get(_isZh, "msg_copied"));
                }
            }
        }

        private bool HandleLaunchChatGptClick()
        {
            if (!SaveCurrentFormConfig(false))
            {
                return false;
            }

            if (_config.guard.auto_fix_codex_toml)
            {
                CodexConfigFixer.InspectAndFix(true, null);
            }

            int effectivePort = _config.proxy.port;
            if (_config.bridge.enabled)
            {
                StartBridgeSafely();
                if (!_bridge.IsRunning)
                {
                    MessageBox.Show(this, "Local bridge failed to start.", I18n.Get(_isZh, "msg_error_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                effectivePort = _bridge.ListenPort;
            }

            LaunchResult res = ComLauncher.Launch(_config, effectivePort, true);
            RefreshClientInfoBanner();
            RefreshLiveStats();
            SetStatusMessage(res.Message);

            if (!res.Success)
            {
                MessageBox.Show(this, res.Message, I18n.Get(_isZh, "msg_error_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            else if (_trayIcon != null)
            {
                _trayIcon.ShowBalloonTip(2000, "ChatGPT-proxy", res.Message, ToolTipIcon.Info);
            }
            return true;
        }

        private void HandleLoginWindowClick()
        {
            if (_loginWindowRemainingSeconds > 0)
            {
                RestoreLoginWindowNow();
                return;
            }

            _config = BuildConfigFromControls();
            if (!_config.proxy.enabled && _config.guard.kill_switch)
            {
                MessageBox.Show(this,
                    _isZh ? "上游代理已禁用且 Kill Switch 开启中，请先启用上游代理。" : "Upstream proxy is disabled while Kill Switch is active.",
                    I18n.Get(_isZh, "msg_error_title"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            int secs = _config.launch.temp_sys_proxy_seconds;
            if (secs < 5) secs = 20;

            StartBridgeSafely();
            string targetAddr = _bridge.IsRunning
                ? ("127.0.0.1:" + _bridge.ListenPort)
                : (_config.proxy.host + ":" + _config.proxy.port);

            try
            {
                TempSystemProxyGuard.EnableTempProxy(targetAddr, secs);
                string cliPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory ?? ".", "ChatGPTProxyCli.exe");
                TempSystemProxyGuard.SpawnDetachedRestoreWatchdog(cliPath, secs + 2);

                _loginWindowRemainingSeconds = secs;
                _loginTimer.Start();
                UpdateLoginButtonLabel();
                SetStatusMessage(string.Format("Temp System Proxy enabled: {0} ({1}s)", targetAddr, secs));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, I18n.Get(_isZh, "msg_error_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void HandleLoginTimerTick()
        {
            if (_loginWindowRemainingSeconds > 0)
            {
                _loginWindowRemainingSeconds--;
                if (_loginWindowRemainingSeconds <= 0)
                {
                    RestoreLoginWindowNow();
                    return;
                }
                UpdateLoginButtonLabel();
            }
        }

        private void RestoreLoginWindowNow()
        {
            _loginTimer.Stop();
            _loginWindowRemainingSeconds = 0;
            bool restored = TempSystemProxyGuard.RestoreIfBackedUp();
            UpdateLoginButtonLabel();
            SetStatusMessage(restored ? "Temp System Proxy restored." : I18n.Get(_isZh, "status_ready"));
        }

        private void HandleResetCircuitBreaker()
        {
            _bridge.SetCircuitBroken(false, "");
            if (_config.guard.kill_switch && !_config.proxy.enabled)
            {
                _chkProxyEnabled.Checked = true;
            }
            RefreshLiveStats();
        }

        private void HandleToggleManualCircuitBreaker()
        {
            BridgeStats st = _bridge.GetStats();
            if (st.IsCircuitBroken)
            {
                HandleResetCircuitBreaker();
            }
            else
            {
                _bridge.SetCircuitBroken(true, _isZh ? "管理员手动触发 Kill Switch 熔断测试。" : "Manual Kill Switch circuit breaker tripped.");
                RefreshLiveStats();
            }
        }

        private void HandleFixCodexClick()
        {
            CodexFixResult res = CodexConfigFixer.InspectAndFix(true, null);
            SetStatusMessage(res.Message);
            MessageBox.Show(this, res.ConfigPath + Environment.NewLine + Environment.NewLine + res.Message,
                I18n.Get(_isZh, "msg_info_title"),
                MessageBoxButtons.OK,
                res.ActionTaken == "error" ? MessageBoxIcon.Error : MessageBoxIcon.Information);
        }

        private void HandleTakeOverShortcutsClick()
        {
            string exePath = Assembly.GetExecutingAssembly().Location;
            ShortcutActionResult res = ShortcutManager.TakeOverShortcuts(exePath);
            SetStatusMessage(res.Message);
            MessageBox.Show(this, res.Message, I18n.Get(_isZh, "msg_info_title"),
                MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        }

        private void HandleRestoreAllClick()
        {
            DialogResult dr = MessageBox.Show(this,
                I18n.Get(_isZh, "msg_restore_confirm"),
                I18n.Get(_isZh, "msg_confirm_title"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (dr != DialogResult.Yes)
            {
                return;
            }

            if (_loginWindowRemainingSeconds > 0)
            {
                RestoreLoginWindowNow();
            }
            bool sysRestored = TempSystemProxyGuard.RestoreIfBackedUp();
            ShortcutActionResult scRes = ShortcutManager.RestoreShortcuts();
            ComLauncher.ClearUserProxyEnv();

            if (_config != null && _config.guard != null && _config.guard.hijack_shortcuts)
            {
                _config.guard.hijack_shortcuts = false;
                try
                {
                    ConfigStore.Save(_config);
                    _bridge.UpdateConfig(_config);
                }
                catch (Exception)
                {
                }
            }

            RefreshClientInfoBanner();
            RefreshLiveStats();
            if (_lastDoctorReport != null)
            {
                RenderDoctorCards(_lastDoctorReport, BuildExtraEnvironmentChecks());
            }

            string summary = string.Format("SysProxy={0} | {1}", sysRestored, scRes.Message);
            SetStatusMessage(summary);
            MessageBox.Show(this, summary, I18n.Get(_isZh, "msg_info_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void HandleOpenOfflineWizard()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory ?? ".";
            string startHere = Path.Combine(baseDir, "START-HERE.html");
            string repoWeb = Path.GetFullPath(Path.Combine(baseDir, "..", "resources", "config-web", "index.html"));
            string target = File.Exists(startHere) ? startHere : (File.Exists(repoWeb) ? repoWeb : "");
            if (string.IsNullOrEmpty(target))
            {
                MessageBox.Show(this, "START-HERE.html not found.", I18n.Get(_isZh, "msg_info_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }

        private void HandleOpenLogsDir()
        {
            string dir = AppLogger.GetLogDirectory();
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
        }

        private void HandleCopyRedactedLogs()
        {
            string text = _txtAppLogs.Text;
            if (!string.IsNullOrEmpty(text))
            {
                if (TrySetClipboardText(AppLogger.RedactSensitive(text)))
                {
                    SetStatusMessage(I18n.Get(_isZh, "msg_copied"));
                }
            }
        }

        private bool TrySetClipboardText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            try
            {
                Clipboard.SetText(text);
                return true;
            }
            catch (ExternalException ex)
            {
                AppLogger.Warn("GUI", "剪贴板被占用，复制失败: " + ex.Message);
                SetStatusMessage((_isZh ? "剪贴板被占用，复制失败: " : "Clipboard busy: ") + ex.Message);
                return false;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GUI", "复制文本到剪贴板异常: " + ex.Message);
                SetStatusMessage((_isZh ? "复制失败: " : "Copy failed: ") + ex.Message);
                return false;
            }
        }

        private void HandleBrowseCustomExe()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Filter = "Executable (*.exe)|*.exe|All Files (*.*)|*.*";
                dlg.Title = "Select ChatGPT.exe";
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _txtCustomExe.Text = dlg.FileName;
                    RefreshClientInfoBanner();
                }
            }
        }

        private void RunPortScanAsync()
        {
            _btnScanPorts.Enabled = false;
            _cmbScannedProxies.Items.Clear();
            _cmbScannedProxies.Items.Add("...");
            _cmbScannedProxies.SelectedIndex = 0;

            Task.Run(delegate
            {
                List<DetectedProxy> list = ProxyScanner.ScanLocalProxies();
                if (!IsDisposed && IsHandleCreated)
                {
                    try
                    {
                        BeginInvoke(new MethodInvoker(delegate
                        {
                            if (IsDisposed) return;
                            _lastScannedProxies = list;
                            _cmbScannedProxies.Items.Clear();
                            if (list.Count == 0)
                            {
                                _cmbScannedProxies.Items.Add(I18n.Get(_isZh, "scan_none"));
                                _cmbScannedProxies.SelectedIndex = 0;
                            }
                            else
                            {
                                _cmbScannedProxies.Items.Add(I18n.Format(_isZh, "scan_found_fmt", list.Count));
                                for (int i = 0; i < list.Count; i++)
                                {
                                    DetectedProxy dp = list[i];
                                    string label = string.Format("{0}:{1} [{2}] {3}",
                                        dp.Host,
                                        dp.Port,
                                        dp.ProtocolGuess,
                                        string.IsNullOrEmpty(dp.ProcessName) ? ("PID " + dp.Pid) : dp.ProcessName);
                                    _cmbScannedProxies.Items.Add(label);
                                }
                                _cmbScannedProxies.SelectedIndex = 0;
                            }
                            _btnScanPorts.Enabled = true;
                        }));
                    }
                    catch (ObjectDisposedException)
                    {
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }
            });
        }

        private void HandleScannedProxySelected(object sender, EventArgs e)
        {
            int idx = _cmbScannedProxies.SelectedIndex;
            if (idx <= 0 || _lastScannedProxies == null || idx - 1 >= _lastScannedProxies.Count)
            {
                return;
            }

            DetectedProxy dp = _lastScannedProxies[idx - 1];
            _suppressUiEvents = true;
            try
            {
                _chkProxyEnabled.SetCheckedSilent(true);
                _txtProxyHost.Text = dp.Host;
                _numProxyPort.Value = ClampNumeric(_numProxyPort, dp.Port);
                string mappedType = dp.ProtocolGuess == "socks5" ? "socks5" : "http";
                _cmbProxyType.SelectedItem = mappedType;
            }
            finally
            {
                _suppressUiEvents = false;
            }
            SaveCurrentFormConfig(true);
        }

        private void RunConnectivityTestAsync()
        {
            if (_isTestingConn) return;
            _isTestingConn = true;
            _btnTestConn.Enabled = false;
            _btnTestConn.Text = I18n.Get(_isZh, "btn_testing");

            ProxyConfig snapshot = BuildConfigFromControls();
            Task.Run(async delegate
            {
                ConnectivityResult res = await ConnectivityTester.TestUpstreamAsync(
                    snapshot.proxy, "chatgpt.com", 443, 8000, true).ConfigureAwait(false);

                if (!IsDisposed && IsHandleCreated)
                {
                    try
                    {
                        BeginInvoke(new MethodInvoker(delegate
                        {
                            if (IsDisposed) return;
                            _isTestingConn = false;
                            _btnTestConn.Enabled = true;
                            _btnTestConn.Text = I18n.Get(_isZh, "btn_test_conn");
                            if (res.Success)
                            {
                                _testResultPanel.BackColor = _palette.SuccessSoft;
                                _lblTestResult.ForeColor = _palette.Success;
                                _lblTestResult.Text = I18n.Format(_isZh, "test_ok_fmt", res.ProtocolDetected, res.LatencyMs);
                            }
                            else
                            {
                                _testResultPanel.BackColor = _palette.DangerSoft;
                                _lblTestResult.ForeColor = _palette.Danger;
                                _lblTestResult.Text = I18n.Format(_isZh, "test_fail_fmt", res.ProtocolDetected, AppLogger.RedactSensitive(res.ErrorMessage));
                            }
                        }));
                    }
                    catch (ObjectDisposedException)
                    {
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }
            });
        }

        private void RunDoctorAsync(bool applyFix)
        {
            if (_isRunningDoctor) return;
            _isRunningDoctor = true;
            _btnRunDoctor.Enabled = false;
            _btnDoctorFix.Enabled = false;
            _pillDoctorOverall.PillText = "...";
            _pillDoctorOverall.SetStyleColors(_palette.InfoSoft, _palette.Info, _palette.Info);
            SetStatusMessage(I18n.Get(_isZh, "doctor_running"));

            ProxyConfig snapshot = BuildConfigFromControls();
            Task.Run(delegate
            {
                DoctorReport report = DoctorService.RunDiagnostics(snapshot, applyFix);
                List<DoctorCheckItem> extraChecks = BuildExtraEnvironmentChecks();
                if (!IsDisposed && IsHandleCreated)
                {
                    try
                    {
                        BeginInvoke(new MethodInvoker(delegate
                        {
                            if (IsDisposed) return;
                            _isRunningDoctor = false;
                            _btnRunDoctor.Enabled = true;
                            _btnDoctorFix.Enabled = true;
                            _lastDoctorReport = report;
                            RenderDoctorCards(report, extraChecks);
                            SetStatusMessage(I18n.Get(_isZh, "status_ready"));
                        }));
                    }
                    catch (ObjectDisposedException)
                    {
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }
            });
        }

        private List<DoctorCheckItem> BuildExtraEnvironmentChecks()
        {
            List<DoctorCheckItem> extras = new List<DoctorCheckItem>();

            // 7th check: .NET Runtime & User Proxy Env
            DoctorCheckItem envItem = new DoctorCheckItem();
            envItem.Id = "runtime_and_env";
            envItem.Name = I18n.Get(_isZh, "doc_card_env_name");
            int releaseVal = 0;
            try
            {
                using (RegistryKey ndp = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", false))
                {
                    if (ndp != null)
                    {
                        object r = ndp.GetValue("Release");
                        if (r != null) releaseVal = Convert.ToInt32(r);
                    }
                }
            }
            catch (Exception)
            {
            }
            string httpEnv = Environment.GetEnvironmentVariable("HTTP_PROXY", EnvironmentVariableTarget.User) ?? "";
            string nodeEnv = Environment.GetEnvironmentVariable("NODE_USE_ENV_PROXY", EnvironmentVariableTarget.User) ?? "";
            envItem.Status = releaseVal >= 528040 ? "ok" : "warn";
            envItem.Detail = string.Format("OS={0} | .NET Release={1} | HTTP_PROXY={2} | NODE_USE_ENV_PROXY={3}",
                Environment.OSVersion.VersionString,
                releaseVal,
                string.IsNullOrEmpty(httpEnv) ? "<unset>" : httpEnv,
                string.IsNullOrEmpty(nodeEnv) ? "<unset>" : nodeEnv);
            extras.Add(envItem);

            // 8th check: Shortcut Takeover Status
            DoctorCheckItem scItem = new DoctorCheckItem();
            scItem.Id = "shortcut_status";
            scItem.Name = I18n.Get(_isZh, "doc_card_shortcut_name");
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string proxyLnk = string.IsNullOrEmpty(desktop) ? "" : Path.Combine(desktop, "ChatGPT (代理).lnk");
            bool hasLnk = !string.IsNullOrEmpty(proxyLnk) && File.Exists(proxyLnk);
            bool hasBak = File.Exists(Path.Combine(ShortcutManager.GetBackupDirectory(), "manifest.json"));
            scItem.Status = hasLnk ? "ok" : "info";
            scItem.Detail = string.Format("Desktop 'ChatGPT (代理).lnk'={0} | Backup Manifest={1}", hasLnk, hasBak);
            if (!hasLnk)
            {
                scItem.Suggestion = _isZh ? "可在「控制台总览」点击「接管桌面快捷方式」。" : "Click 'Take Over Desktop Shortcuts' in Overview to create one.";
            }
            extras.Add(scItem);

            return extras;
        }

        private void RenderDoctorCards(DoctorReport report, List<DoctorCheckItem> extraChecks)
        {
            _doctorCardsFlow.SuspendLayout();
            while (_doctorCardsFlow.Controls.Count > 0)
            {
                Control oldCard = _doctorCardsFlow.Controls[0];
                _doctorCardsFlow.Controls.RemoveAt(0);
                oldCard.Dispose();
            }

            List<DoctorCheckItem> allItems = new List<DoctorCheckItem>();
            if (report != null && report.Checks != null)
            {
                allItems.AddRange(report.Checks);
            }
            if (extraChecks != null)
            {
                allItems.AddRange(extraChecks);
            }

            string overall = report != null ? report.OverallStatus : "ok";
            if (overall == "fail")
            {
                _pillDoctorOverall.PillText = I18n.Get(_isZh, "doctor_overall_fail");
                _pillDoctorOverall.SetStyleColors(_palette.DangerSoft, _palette.Danger, _palette.Danger);
            }
            else if (overall == "warn")
            {
                _pillDoctorOverall.PillText = I18n.Get(_isZh, "doctor_overall_warn");
                _pillDoctorOverall.SetStyleColors(_palette.WarningSoft, _palette.Warning, _palette.Warning);
            }
            else
            {
                _pillDoctorOverall.PillText = I18n.Get(_isZh, "doctor_overall_ok");
                _pillDoctorOverall.SetStyleColors(_palette.SuccessSoft, _palette.Success, _palette.Success);
            }

            int cardWidth = Math.Max(460, _doctorCardsFlow.ClientSize.Width - 28);
            for (int i = 0; i < allItems.Count; i++)
            {
                DoctorCheckItem item = allItems[i];
                ModernCardPanel card = new ModernCardPanel();
                card.Width = cardWidth;
                card.Margin = new Padding(4, 4, 4, 6);
                card.Padding = new Padding(14, 10, 14, 10);
                card.CardBackground = _palette.CardBg;
                card.BorderColor = _palette.Border;
                card.ShowLeftAccent = true;

                Color stColor = _palette.Info;
                Color stSoft = _palette.InfoSoft;
                string badgeText = "INFO";
                if (item.Status == "ok")
                {
                    stColor = _palette.Success;
                    stSoft = _palette.SuccessSoft;
                    badgeText = "PASS";
                }
                else if (item.Status == "warn")
                {
                    stColor = _palette.Warning;
                    stSoft = _palette.WarningSoft;
                    badgeText = "WARN";
                }
                else if (item.Status == "fail")
                {
                    stColor = _palette.Danger;
                    stSoft = _palette.DangerSoft;
                    badgeText = "FAIL";
                }
                card.LeftAccentColor = stColor;

                StatusPill pill = new StatusPill();
                pill.PillText = badgeText;
                pill.SetStyleColors(stSoft, stColor, stColor);
                pill.Size = new Size(68, 22);
                pill.Location = new Point(16, 12);

                Label lblName = new Label();
                lblName.AutoSize = true;
                lblName.Font = _doctorCardTitleFont;
                lblName.ForeColor = _palette.TextPrimary;
                lblName.Location = new Point(94, 13);
                lblName.Text = string.Format("{0}. {1}", i + 1, item.Name);

                Label lblDetail = new Label();
                lblDetail.AutoSize = true;
                lblDetail.MaximumSize = new Size(cardWidth - 36, 0);
                lblDetail.Font = _doctorCardDetailFont;
                lblDetail.ForeColor = _palette.TextSecondary;
                lblDetail.Location = new Point(16, 40);
                lblDetail.Text = item.Detail;

                card.Controls.Add(pill);
                card.Controls.Add(lblName);
                card.Controls.Add(lblDetail);

                int cardHeight = 46 + lblDetail.PreferredHeight;
                if (!string.IsNullOrEmpty(item.Suggestion))
                {
                    Label lblSug = new Label();
                    lblSug.AutoSize = true;
                    lblSug.MaximumSize = new Size(cardWidth - 36, 0);
                    lblSug.Font = _doctorCardSugFont;
                    lblSug.ForeColor = _palette.Warning;
                    lblSug.Location = new Point(16, cardHeight + 4);
                    lblSug.Text = I18n.Get(_isZh, "doc_card_suggestion_prefix") + item.Suggestion;
                    card.Controls.Add(lblSug);
                    cardHeight += lblSug.PreferredHeight + 8;
                }

                card.Height = Math.Max(74, cardHeight + 10);
                _doctorCardsFlow.Controls.Add(card);
            }

            _doctorCardsFlow.ResumeLayout(true);
        }

        private void ResizeDoctorCards()
        {
            if (_doctorCardsFlow == null) return;
            int w = Math.Max(460, _doctorCardsFlow.ClientSize.Width - 28);
            for (int i = 0; i < _doctorCardsFlow.Controls.Count; i++)
            {
                _doctorCardsFlow.Controls[i].Width = w;
            }
        }

        private void RefreshLiveStats()
        {
            BridgeStats st = _bridge.GetStats();

            if (st.IsRunning)
            {
                _lblKpiBridgeValue.Text = I18n.Format(_isZh, "kpi_bridge_running", st.ListenPort);
                _lblKpiBridgeSub.Text = string.Format("http://{0}:{1}", _config.bridge.listen_host, st.ListenPort);
                _kpiBridgeCard.LeftAccentColor = st.IsCircuitBroken ? _palette.Danger : _palette.Success;
                _btnToggleBridge.Text = I18n.Get(_isZh, "btn_bridge_stop");
            }
            else
            {
                _lblKpiBridgeValue.Text = I18n.Get(_isZh, "kpi_bridge_stopped");
                _lblKpiBridgeSub.Text = _config.bridge.enabled ? "Auto-start on launch" : "Bridge disabled";
                _kpiBridgeCard.LeftAccentColor = _palette.TextMuted;
                _btnToggleBridge.Text = I18n.Get(_isZh, "btn_bridge_start");
            }

            _lblKpiConnValue.Text = string.Format("{0} / {1} / {2}",
                st.ActiveConnections, st.TotalConnections, st.BlockedByKillSwitch);
            _lblKpiConnSub.Text = string.Format("Failed: {0}", st.FailedConnections);
            _kpiConnCard.LeftAccentColor = st.BlockedByKillSwitch > 0 ? _palette.Warning : _palette.Info;

            _lblKpiTrafficValue.Text = string.Format("{0} / {1}",
                FormatBytes(st.BytesSent), FormatBytes(st.BytesReceived));
            _lblKpiTrafficSub.Text = _config.proxy.enabled
                ? string.Format("{0}://{1}:{2}", _config.proxy.type, _config.proxy.host, _config.proxy.port)
                : "Direct / Blocked";
            _kpiTrafficCard.LeftAccentColor = _palette.Accent;

            if (st.IsCircuitBroken)
            {
                _lblKpiGuardValue.Text = I18n.Get(_isZh, "kpi_guard_broken");
                _lblKpiGuardValue.ForeColor = _palette.Danger;
                _lblKpiGuardSub.Text = string.IsNullOrEmpty(st.CircuitBreakReason) ? "503 / 0x01" : st.CircuitBreakReason;
                _kpiGuardCard.LeftAccentColor = _palette.Danger;
                _killBanner.Visible = true;
            }
            else if (_config.guard.kill_switch)
            {
                _lblKpiGuardValue.Text = I18n.Get(_isZh, "kpi_guard_armed");
                _lblKpiGuardValue.ForeColor = _palette.Success;
                _lblKpiGuardSub.Text = "Strict No-Direct Policy";
                _kpiGuardCard.LeftAccentColor = _palette.Success;
                _killBanner.Visible = false;
            }
            else
            {
                _lblKpiGuardValue.Text = I18n.Get(_isZh, "kpi_guard_off");
                _lblKpiGuardValue.ForeColor = _palette.TextSecondary;
                _lblKpiGuardSub.Text = "Fallback Allowed";
                _kpiGuardCard.LeftAccentColor = _palette.BorderStrong;
                _killBanner.Visible = false;
            }

            Icon targetIcon = st.IsCircuitBroken ? _iconBroken : (st.IsRunning ? _iconActive : _iconStopped);
            if (_trayIcon != null)
            {
                _trayIcon.Icon = targetIcon;
                string trayTip = st.IsCircuitBroken
                    ? "ChatGPT-proxy [KILL SWITCH]"
                    : (st.IsRunning ? ("ChatGPT-proxy :" + st.ListenPort) : "ChatGPT-proxy (Stopped)");
                _trayIcon.Text = trayTip.Length > 63 ? trayTip.Substring(0, 63) : trayTip;
            }

            if (st.IsCircuitBroken && !_lastBrokenNotified)
            {
                _lastBrokenNotified = true;
                if (_trayIcon != null)
                {
                    _trayIcon.ShowBalloonTip(3000,
                        I18n.Get(_isZh, "tray_broken_title"),
                        I18n.Get(_isZh, "tray_broken_body"),
                        ToolTipIcon.Warning);
                }
            }
            else if (!st.IsCircuitBroken)
            {
                _lastBrokenNotified = false;
            }
        }

        private void RefreshClientInfoBanner()
        {
            ChatGptInstallInfo info = ChatGptLocator.Detect((_txtCustomExe.Text ?? "").Trim());
            if (!info.IsInstalled)
            {
                _lblClientStatus.Text = I18n.Get(_isZh, "lbl_client_status_prefix") + " " + I18n.Get(_isZh, "client_not_found");
                _lblClientStatus.ForeColor = _palette.Warning;
            }
            else
            {
                string entry = info.InstallType == "msix" ? info.AppUserModelId : info.ExecutablePath;
                string msg = I18n.Format(_isZh, "client_found_fmt",
                    info.InstallType.ToUpperInvariant(),
                    string.IsNullOrEmpty(info.Version) ? "?" : info.Version,
                    entry);
                if (info.IsRunning)
                {
                    msg += I18n.Get(_isZh, "client_running_suffix");
                }
                _lblClientStatus.Text = I18n.Get(_isZh, "lbl_client_status_prefix") + " " + msg;
                _lblClientStatus.ForeColor = _palette.Success;
            }
        }

        private void HandleBridgeConnectionEvent(BridgeConnectionEvent evt)
        {
            if (evt == null || IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    if (IsDisposed) return;
                    ListViewItem item = new ListViewItem(DateTime.Now.ToString("HH:mm:ss"));
                    item.SubItems.Add(evt.ClientProtocol);
                    item.SubItems.Add(string.Format("{0}:{1}", evt.TargetHost, evt.TargetPort));
                    item.SubItems.Add(evt.Status);
                    item.SubItems.Add(evt.LatencyMs > 0 ? (evt.LatencyMs + " ms") : "-");
                    item.SubItems.Add(AppLogger.RedactSensitive(evt.Error));

                    if (evt.Status == "KILL_SWITCH_BLOCKED" || evt.Status == "FAILED")
                    {
                        item.ForeColor = _palette.Danger;
                    }
                    else if (evt.Status == "CONNECTED")
                    {
                        item.ForeColor = _palette.Success;
                    }
                    else
                    {
                        item.ForeColor = _palette.TextSecondary;
                    }

                    _lvTunnel.Items.Add(item);
                    while (_lvTunnel.Items.Count > 300)
                    {
                        _lvTunnel.Items.RemoveAt(0);
                    }
                    if (!_pauseTunnelScroll && _lvTunnel.Items.Count > 0)
                    {
                        _lvTunnel.EnsureVisible(_lvTunnel.Items.Count - 1);
                    }
                }));
            }
            catch (Exception)
            {
            }
        }

        private void LoadInitialLogs()
        {
            List<string> lines = AppLogger.GetRecentLines(180);
            if (lines.Count > 0)
            {
                _txtAppLogs.Text = string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine;
                _txtAppLogs.SelectionStart = _txtAppLogs.TextLength;
                _txtAppLogs.ScrollToCaret();
            }
        }

        private void HandleAppLogLine(string line)
        {
            if (string.IsNullOrEmpty(line) || IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    if (IsDisposed) return;
                    if (_txtAppLogs.TextLength > 120000)
                    {
                        _txtAppLogs.Text = _txtAppLogs.Text.Substring(_txtAppLogs.TextLength - 60000);
                    }
                    _txtAppLogs.AppendText(line + Environment.NewLine);
                }));
            }
            catch (Exception)
            {
            }
        }

        private void HandleSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (_themeMode == ThemeMode.System && !IsDisposed && IsHandleCreated)
            {
                try
                {
                    BeginInvoke(new MethodInvoker(delegate
                    {
                        if (!IsDisposed)
                        {
                            ApplyTheme(ThemePalette.FromMode(ThemeMode.System));
                        }
                    }));
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            }
        }

        private void HandleThemeSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents) return;
            int idx = _cmbTheme.SelectedIndex;
            _themeMode = idx == 1 ? ThemeMode.Light : (idx == 2 ? ThemeMode.Dark : ThemeMode.System);
            _config.theme = ThemePalette.ToConfigString(_themeMode);
            try { ConfigStore.Save(_config); } catch (Exception) { }
            ApplyTheme(ThemePalette.FromMode(_themeMode));
        }

        private void HandleLanguageSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents) return;
            _config.language = GetSelectedLanguageConfig();
            _isZh = I18n.ResolveIsChinese(_config.language);
            try { ConfigStore.Save(_config); } catch (Exception) { }
            ApplyLocalization();
        }

        private void SwitchTab(int index)
        {
            _activeTabIndex = index;
            _overviewPage.Visible = (index == 0);
            _doctorPage.Visible = (index == 1);
            _logsPage.Visible = (index == 2);

            _btnTabOverview.Kind = (index == 0) ? ModernButtonKind.Primary : ModernButtonKind.Secondary;
            _btnTabDoctor.Kind = (index == 1) ? ModernButtonKind.Primary : ModernButtonKind.Secondary;
            _btnTabLogs.Kind = (index == 2) ? ModernButtonKind.Primary : ModernButtonKind.Secondary;
        }

        private void ApplyTheme(ThemePalette p)
        {
            _palette = p;
            BackColor = p.WindowBg;
            ForeColor = p.TextPrimary;

            _headerPanel.BackColor = p.HeaderBg;
            _tabBarPanel.BackColor = p.WindowBg;
            _tabContentHost.BackColor = p.WindowBg;
            _overviewPage.BackColor = p.WindowBg;
            _doctorPage.BackColor = p.WindowBg;
            _doctorTopBar.BackColor = p.WindowBg;
            _doctorCardsFlow.BackColor = p.WindowBg;
            _logsPage.BackColor = p.WindowBg;
            _statusBar.BackColor = p.HeaderBg;

            _killBanner.BackColor = p.DangerSoft;
            _lblKillBannerTitle.ForeColor = p.Danger;
            _lblKillBannerDesc.ForeColor = p.TextPrimary;

            for (int i = 0; i < _allCards.Count; i++)
            {
                _allCards[i].CardBackground = p.CardBg;
                _allCards[i].BorderColor = p.Border;
            }
            for (int i = 0; i < _allButtons.Count; i++)
            {
                _allButtons[i].ApplyPalette(p);
            }
            for (int i = 0; i < _allSwitches.Count; i++)
            {
                _allSwitches[i].OnColor = p.Accent;
                _allSwitches[i].OffColor = p.SwitchOffBg;
                _allSwitches[i].ForeColor = p.TextPrimary;
            }
            _chkKillSwitch.OnColor = p.Danger;

            for (int i = 0; i < _primaryLabels.Count; i++)
            {
                _primaryLabels[i].ForeColor = p.TextPrimary;
            }
            for (int i = 0; i < _secondaryLabels.Count; i++)
            {
                _secondaryLabels[i].ForeColor = p.TextSecondary;
            }
            for (int i = 0; i < _inputControls.Count; i++)
            {
                _inputControls[i].BackColor = p.InputBg;
                _inputControls[i].ForeColor = p.TextPrimary;
            }

            _testResultPanel.BackColor = p.CardAltBg;
            _lblTestResult.ForeColor = p.TextSecondary;
            _lvTunnel.BackColor = p.CardBg;
            _lvTunnel.ForeColor = p.TextPrimary;
            _txtAppLogs.BackColor = p.TerminalBg;
            _txtAppLogs.ForeColor = p.TerminalFg;

            ThemePalette.ApplyWindowDarkTitleBar(Handle, p.IsDark);
            if (_lastDoctorReport != null)
            {
                RenderDoctorCards(_lastDoctorReport, BuildExtraEnvironmentChecks());
            }
            RefreshClientInfoBanner();
            RefreshLiveStats();
        }

        private void ApplyLocalization()
        {
            _suppressUiEvents = true;
            try
            {
                Text = I18n.Get(_isZh, "app_title");
                _lblTitle.Text = I18n.Get(_isZh, "app_title");
                _lblSubtitle.Text = I18n.Get(_isZh, "app_subtitle");
                _btnLaunchChatGpt.Text = I18n.Get(_isZh, "btn_launch_chatgpt");
                UpdateLoginButtonLabel();

                _lblThemeCaption.Text = I18n.Get(_isZh, "lbl_theme");
                _cmbTheme.Items.Clear();
                _cmbTheme.Items.AddRange(new object[]
                {
                    I18n.Get(_isZh, "theme_system"),
                    I18n.Get(_isZh, "theme_light"),
                    I18n.Get(_isZh, "theme_dark")
                });
                _cmbTheme.SelectedIndex = _themeMode == ThemeMode.Light ? 1 : (_themeMode == ThemeMode.Dark ? 2 : 0);

                _lblLangCaption.Text = I18n.Get(_isZh, "lbl_lang");
                _cmbLanguage.Items.Clear();
                _cmbLanguage.Items.AddRange(new object[]
                {
                    I18n.Get(_isZh, "lang_auto"),
                    I18n.Get(_isZh, "lang_zh"),
                    I18n.Get(_isZh, "lang_en")
                });
                string langCfg = (_config.language ?? "auto").ToLowerInvariant();
                _cmbLanguage.SelectedIndex = langCfg == "zh-cn" ? 1 : (langCfg == "en" ? 2 : 0);

                _btnTabOverview.Text = I18n.Get(_isZh, "tab_overview");
                _btnTabDoctor.Text = I18n.Get(_isZh, "tab_doctor");
                _btnTabLogs.Text = I18n.Get(_isZh, "tab_logs");

                _lblKillBannerTitle.Text = I18n.Get(_isZh, "kill_banner_title");
                _lblKillBannerDesc.Text = I18n.Get(_isZh, "kill_banner_desc");
                _btnKillBannerReset.Text = I18n.Get(_isZh, "kill_banner_reset");

                _lblKpiBridgeTitle.Text = I18n.Get(_isZh, "kpi_bridge_title");
                _lblKpiConnTitle.Text = I18n.Get(_isZh, "kpi_conn_title");
                _lblKpiTrafficTitle.Text = I18n.Get(_isZh, "kpi_traffic_title");
                _lblKpiGuardTitle.Text = I18n.Get(_isZh, "kpi_guard_title");

                _lblCardProxyTitle.Text = I18n.Get(_isZh, "card_proxy_title");
                _chkProxyEnabled.LabelText = I18n.Get(_isZh, "lbl_proxy_enabled");
                _lblScanCaption.Text = I18n.Get(_isZh, "lbl_scan_local");
                _btnScanPorts.Text = I18n.Get(_isZh, "btn_scan_ports");
                if (_cmbScannedProxies.Items.Count == 0)
                {
                    _cmbScannedProxies.Items.Add(I18n.Get(_isZh, "scan_placeholder"));
                    _cmbScannedProxies.SelectedIndex = 0;
                }
                _lblProto.Text = I18n.Get(_isZh, "lbl_proto");
                _lblHost.Text = I18n.Get(_isZh, "lbl_host");
                _lblPort.Text = I18n.Get(_isZh, "lbl_port");
                _lblUser.Text = I18n.Get(_isZh, "lbl_username");
                _lblPass.Text = I18n.Get(_isZh, "lbl_password");
                _btnTogglePass.Text = I18n.Get(_isZh, _passwordVisible ? "btn_hide_pwd" : "btn_show_pwd");
                _btnTestConn.Text = I18n.Get(_isZh, _isTestingConn ? "btn_testing" : "btn_test_conn");
                _btnSaveCfg.Text = I18n.Get(_isZh, "btn_save_cfg");
                _btnReloadCfg.Text = I18n.Get(_isZh, "btn_reload_cfg");
                if (string.IsNullOrEmpty(_lblTestResult.Text))
                {
                    _lblTestResult.Text = I18n.Get(_isZh, "test_idle");
                }

                _lblCardLaunchTitle.Text = I18n.Get(_isZh, "card_launch_title");
                _chkBridgeEnabled.LabelText = I18n.Get(_isZh, "lbl_bridge_enabled");
                _lblBridgePort.Text = I18n.Get(_isZh, "lbl_bridge_port");
                _btnCopyBridge.Text = I18n.Get(_isZh, "btn_copy_bridge");
                _lblTargetMode.Text = I18n.Get(_isZh, "lbl_target_mode");

                string currentMode = _config.launch.target_mode;
                _cmbTargetMode.Items.Clear();
                _cmbTargetMode.Items.AddRange(new object[]
                {
                    I18n.Get(_isZh, "mode_auto"),
                    I18n.Get(_isZh, "mode_msix"),
                    I18n.Get(_isZh, "mode_standalone")
                });
                SetTargetModeComboSelection(currentMode);

                _lblCustomExe.Text = I18n.Get(_isZh, "lbl_custom_exe");
                _btnBrowseExe.Text = I18n.Get(_isZh, "btn_browse");
                _chkDisableQuic.LabelText = I18n.Get(_isZh, "lbl_disable_quic");
                _chkInjectEnv.LabelText = I18n.Get(_isZh, "lbl_inject_env");
                _lblSysProxySec.Text = I18n.Get(_isZh, "lbl_sys_proxy_sec");
                _lblBypass.Text = I18n.Get(_isZh, "lbl_bypass");

                _lblCardGuardTitle.Text = I18n.Get(_isZh, "card_guard_title");
                _chkKillSwitch.LabelText = I18n.Get(_isZh, "lbl_kill_switch");
                _chkAutoFixToml.LabelText = I18n.Get(_isZh, "lbl_auto_fix_toml");
                _btnToggleBreaker.Text = I18n.Get(_isZh, "btn_toggle_break");
                _btnFixCodex.Text = I18n.Get(_isZh, "btn_fix_codex");
                _btnTakeoverShortcuts.Text = I18n.Get(_isZh, "btn_takeover_shortcuts");
                _btnRestoreAll.Text = I18n.Get(_isZh, "btn_restore_all");
                _btnOpenWizard.Text = I18n.Get(_isZh, "btn_open_wizard");
                _btnOpenLogs.Text = I18n.Get(_isZh, "btn_open_logs_dir");

                _lblDoctorTitle.Text = I18n.Get(_isZh, "doctor_header_title");
                _btnRunDoctor.Text = I18n.Get(_isZh, "btn_run_doctor");
                _btnDoctorFix.Text = I18n.Get(_isZh, "btn_doctor_fix");

                _lblTunnelTitle.Text = I18n.Get(_isZh, "logs_tunnel_title");
                _btnClearTunnel.Text = I18n.Get(_isZh, "btn_clear_tunnel");
                _btnPauseTunnel.Text = I18n.Get(_isZh, _pauseTunnelScroll ? "btn_resume_scroll" : "btn_pause_scroll");
                _colTime.Text = I18n.Get(_isZh, "col_time");
                _colProto.Text = I18n.Get(_isZh, "col_proto");
                _colTarget.Text = I18n.Get(_isZh, "col_target");
                _colStatus.Text = I18n.Get(_isZh, "col_status");
                _colLatency.Text = I18n.Get(_isZh, "col_latency");
                _colDetail.Text = I18n.Get(_isZh, "col_detail");

                _lblAppLogsTitle.Text = I18n.Get(_isZh, "logs_app_title");
                _btnCopyLogs.Text = I18n.Get(_isZh, "btn_copy_logs");
                _btnLogsOpenDir.Text = I18n.Get(_isZh, "btn_open_logs_dir");
                _btnClearLogsView.Text = I18n.Get(_isZh, "btn_clear_tunnel");

                _trayShowItem.Text = I18n.Get(_isZh, "tray_show");
                _trayLaunchItem.Text = I18n.Get(_isZh, "tray_launch");
                _trayBridgeItem.Text = I18n.Get(_isZh, "tray_bridge_toggle");
                _trayLoginItem.Text = I18n.Get(_isZh, "tray_login_window");
                _trayKillSwitchItem.Text = I18n.Get(_isZh, "tray_kill_switch");
                _trayLogsItem.Text = I18n.Get(_isZh, "tray_open_logs");
                _trayExitItem.Text = I18n.Get(_isZh, "tray_exit");

                _lblStatusMessage.Text = I18n.Get(_isZh, "status_ready");
                SwitchTab(_activeTabIndex);
                RefreshClientInfoBanner();
                RefreshLiveStats();
                if (_lastDoctorReport != null)
                {
                    RenderDoctorCards(_lastDoctorReport, BuildExtraEnvironmentChecks());
                }
            }
            finally
            {
                _suppressUiEvents = false;
            }
        }

        private void UpdateLoginButtonLabel()
        {
            if (_loginWindowRemainingSeconds > 0)
            {
                _btnLoginWindow.Kind = ModernButtonKind.Warning;
                _btnLoginWindow.Text = I18n.Format(_isZh, "btn_login_active_fmt", _loginWindowRemainingSeconds);
            }
            else
            {
                _btnLoginWindow.Kind = ModernButtonKind.Secondary;
                int secs = _config != null && _config.launch != null ? _config.launch.temp_sys_proxy_seconds : 20;
                _btnLoginWindow.Text = I18n.Format(_isZh, "btn_login_window_fmt", secs);
            }
        }

        private void SetStatusMessage(string message)
        {
            if (_lblStatusMessage != null)
            {
                _lblStatusMessage.Text = AppLogger.RedactSensitive(message ?? "");
            }
        }

        private string GetSelectedLanguageConfig()
        {
            int idx = _cmbLanguage.SelectedIndex;
            if (idx == 1) return "zh-cn";
            if (idx == 2) return "en";
            return "auto";
        }

        private string GetSelectedTargetModeConfig()
        {
            int idx = _cmbTargetMode.SelectedIndex;
            if (idx == 1) return "msix";
            if (idx == 2) return "standalone";
            return "auto";
        }

        private void SetTargetModeComboSelection(string mode)
        {
            if (_cmbTargetMode.Items.Count < 3) return;
            string m = string.IsNullOrWhiteSpace(mode) ? "auto" : mode.Trim().ToLowerInvariant();
            _cmbTargetMode.SelectedIndex = m == "msix" ? 1 : (m == "standalone" ? 2 : 0);
        }

        private static List<string> ParseBypassList(string raw)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrWhiteSpace(raw))
            {
                return list;
            }
            string[] parts = raw.Split(new char[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string t = parts[i].Trim();
                if (!string.IsNullOrEmpty(t) && !list.Contains(t))
                {
                    list.Add(t);
                }
            }
            return list;
        }

        private static decimal ClampNumeric(NumericUpDown num, int value)
        {
            if (value < (int)num.Minimum) return num.Minimum;
            if (value > (int)num.Maximum) return num.Maximum;
            return value;
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            double kb = bytes / 1024.0;
            if (kb < 1024.0) return kb.ToString("F1") + " KB";
            double mb = kb / 1024.0;
            if (mb < 1024.0) return mb.ToString("F2") + " MB";
            double gb = mb / 1024.0;
            return gb.ToString("F2") + " GB";
        }

        private static void EnableListViewDoubleBuffer(ListView lv)
        {
            try
            {
                PropertyInfo prop = typeof(ListView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
                if (prop != null)
                {
                    prop.SetValue(lv, true, null);
                }
            }
            catch (Exception)
            {
            }
        }

        private ModernButton CreateButton(ModernButtonKind kind, int width, int height)
        {
            ModernButton btn = new ModernButton();
            btn.Kind = kind;
            btn.Size = new Size(width, height);
            _allButtons.Add(btn);
            return btn;
        }

        private ModernToggleSwitch CreateSwitch(Control parent, int x, int y, int width)
        {
            ModernToggleSwitch sw = new ModernToggleSwitch();
            sw.Location = new Point(x, y);
            sw.Size = new Size(width, 24);
            sw.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            parent.Controls.Add(sw);
            _allSwitches.Add(sw);
            return sw;
        }

        private Label CreateSectionTitle(Control parent, int x, int y)
        {
            Label lbl = new Label();
            lbl.AutoSize = true;
            lbl.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            lbl.Location = new Point(x, y);
            parent.Controls.Add(lbl);
            _primaryLabels.Add(lbl);
            return lbl;
        }

        private Label CreateLabel(Control parent, int x, int y, bool primary)
        {
            Label lbl = new Label();
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y);
            parent.Controls.Add(lbl);
            if (primary)
            {
                _primaryLabels.Add(lbl);
            }
            else
            {
                _secondaryLabels.Add(lbl);
            }
            return lbl;
        }
    }
}
