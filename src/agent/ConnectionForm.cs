using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace PcKvm
{
    sealed class ConnectionForm : Form
    {
        sealed class DeviceChoice
        {
            public readonly string Serial;
            public readonly string Label;
            public DeviceChoice(string serial, string label) { Serial = serial; Label = label; }
            public override string ToString() { return Label; }
        }

        readonly Label _heading;
        readonly Panel _viewport;
        readonly ConnectionCoordinator _connection;
        readonly RadioButton _usbMode, _wifiMode;
        readonly ComboBox _devices;
        readonly DeviceDiagram _diagram;
        readonly Label _edgeHint, _shortcutHint;
        readonly TextBox _endpoint, _pairIp, _pairPort, _pairCode;
        readonly Button _pairButton;
        readonly Label _status, _sessionNote;
        readonly MenuItem _chooseAdb, _adbInfo;
        readonly Func<bool> _canControlAndroid;
        readonly Label _summary, _instructions, _errorDetails;
        readonly Config _config;
        readonly Func<bool> _isControlling, _switchingAvailable;
        readonly System.Windows.Forms.Timer _statusTimer;
        bool _showPairing;
        List<AdbDevice> _knownDevices = new List<AdbDevice>();
        bool _refreshing;
        bool _pairJustCompleted;
        string _lastPairIp = "";

        public event EventHandler OpenSettingsRequested;
        public event EventHandler ControlAndroidRequested;
        public event EventHandler ReturnToComputerRequested;

        public ConnectionForm(ConnectionCoordinator connection, Config config,
            Func<bool> isControlling = null, Func<bool> switchingAvailable = null, Func<bool> canControlAndroid = null)
        {
            _connection = connection;
            _canControlAndroid = canControlAndroid ?? delegate { return true; };
            _config = config;
            _isControlling = isControlling ?? delegate { return false; };
            _switchingAvailable = switchingAvailable ?? delegate { return true; };
            Text = "PC-KVM · 设备与连接";
            TableLayoutPanel root = DesktopStyle.Window(this);
            _summary = DesktopStyle.Title("", 15);
            _summary.Name = "DeviceSummary";
            _instructions = DesktopStyle.Caption("", true);
            _instructions.Name = "ControlInstructions";
            _diagram = new DeviceDiagram();
            root.Controls.Add(DeviceDiagram.Sidebar(_diagram, _summary, _instructions), 0, 0);

            TableLayoutPanel page = DesktopStyle.Stack(4, 1);
            root.Controls.Add(page, 1, 0);
            TableLayoutPanel header = DesktopStyle.Grid(1, 3);
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Margin = new Padding(0, 0, 0, 18);
            _heading = DesktopStyle.Title("", 17);
            _heading.Margin = new Padding(0, 4, 0, 0);
            header.Controls.Add(_heading, 0, 0);
            header.Controls.Add(new ActionButton("OpenSettings", "设置", false, delegate {
                EventHandler requested = OpenSettingsRequested;
                if (requested != null) requested(this, EventArgs.Empty);
            }) { Width = 60 }, 1, 0);
            Button more = new ActionButton("MoreActions", "•••", false, null) { AccessibleName = "更多", Width = 44 };
            ContextMenu menu = new ContextMenu();
            _chooseAdb = menu.MenuItems.Add("选择 ADB 程序…", delegate { BrowseAdb(); });
            _adbInfo = menu.MenuItems.Add("ADB · " + connection.AdbPath);
            _adbInfo.Enabled = false;
            menu.MenuItems.Add("-");
            menu.MenuItems.Add("忘记设备…", delegate { Forget(); RenderState(); });
            more.Click += delegate { menu.Show(more, new Point(0, more.Height)); };
            more.Disposed += delegate { menu.Dispose(); };
            header.Controls.Add(more, 2, 0);
            page.Controls.Add(header, 0, 0);

            TableLayoutPanel sections = DesktopStyle.Grid(6, 1);
            _viewport = DesktopStyle.Scroll("ConnectionContentViewport", sections);
            page.Controls.Add(_viewport, 0, 1);
            ProgressBar progress = new ProgressBar { Name = "Progress", Style = ProgressBarStyle.Marquee,
                Height = 5, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 20) };
            sections.Controls.Add(progress, 0, 0);
            _errorDetails = DesktopStyle.Caption("");
            _errorDetails.Name = "ErrorDetails";
            _errorDetails.ForeColor = Color.Firebrick;
            TableLayoutPanel errors = DesktopStyle.Grid(1, 1);
            errors.Controls.Add(_errorDetails, 0, 0);
            sections.Controls.Add(Section("ErrorCard", errors), 0, 1);

            TableLayoutPanel device = DesktopStyle.Grid(4, 1);
            device.Controls.Add(DesktopStyle.Caption("连接方式"), 0, 0);
            _usbMode = new ChoiceButton("UsbMode", "USB 传输", "\uE88E");
            _wifiMode = new ChoiceButton("WifiMode", "独立 Wi-Fi", "\uE701");
            _wifiMode.Checked = config.ConnectionMode == "WirelessTls";
            _usbMode.Checked = !_wifiMode.Checked;
            device.Controls.Add(DesktopStyle.Segments(_usbMode, _wifiMode), 0, 1);
            Label target = DesktopStyle.Caption("目标设备");
            target.Margin = new Padding(0, 16, 0, 7);
            device.Controls.Add(target, 0, 2);
            TableLayoutPanel selection = DesktopStyle.Grid(1, 2);
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _devices = new ComboBox { Name = "ConnectionDevices", DropDownStyle = ComboBoxStyle.DropDownList };
            selection.Controls.Add(DesktopStyle.Field(_devices, "目标设备"), 0, 0);
            selection.Controls.Add(new ActionButton("RefreshDevices", "刷新", false,
                delegate { RefreshDevices(); }) { Width = 58 }, 1, 0);
            device.Controls.Add(selection, 0, 3);
            sections.Controls.Add(Section("DeviceCard", device), 0, 2);

            TableLayoutPanel address = DesktopStyle.Grid(3, 1);
            TableLayoutPanel addressTitle = DesktopStyle.Grid(1, 2);
            addressTitle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            addressTitle.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Label addressLabel = DesktopStyle.Caption("连接地址");
            addressLabel.Margin = new Padding(0, 5, 0, 6);
            addressTitle.Controls.Add(addressLabel, 0, 0);
            addressTitle.Controls.Add(new ActionButton("ShowPairing", "配对新设备", false,
                delegate { ShowPairing(true); }) { Height = 30, Width = 92 }, 1, 0);
            address.Controls.Add(addressTitle, 0, 0);
            _endpoint = new TextBox { Name = "ConnectionEndpoint", Text = config.WirelessLastEndpoint };
            address.Controls.Add(DesktopStyle.Field(_endpoint, "连接地址"), 0, 1);
            Label hint = DesktopStyle.Caption("填写无线调试首页的地址，例如 192.168.1.20:38571", true);
            hint.Margin = new Padding(0, 6, 0, 0);
            address.Controls.Add(hint, 0, 2);
            sections.Controls.Add(Section("ConnectionCard", address), 0, 3);

            TableLayoutPanel pairing = DesktopStyle.Grid(4, 2);
            pairing.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63));
            pairing.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
            pairing.Controls.Add(DesktopStyle.Caption("配对 IP"), 0, 0);
            pairing.Controls.Add(DesktopStyle.Caption("配对端口"), 1, 0);
            _pairIp = new TextBox { Name = "PairIp" };
            _pairPort = new TextBox { Name = "PairPort", MaxLength = 5 };
            _pairCode = new TextBox { Name = "PairCode", MaxLength = 6, UseSystemPasswordChar = true };
            Panel ip = DesktopStyle.Field(_pairIp, "配对 IP");
            ip.Margin = new Padding(0, 0, 10, 18);
            pairing.Controls.Add(ip, 0, 1);
            pairing.Controls.Add(DesktopStyle.Field(_pairPort, "配对端口"), 1, 1);
            pairing.Controls.Add(DesktopStyle.Caption("六位配对码"), 0, 2);
            Panel code = DesktopStyle.Field(_pairCode, "六位配对码");
            pairing.Controls.Add(code, 0, 3);
            pairing.SetColumnSpan(code, 2);
            sections.Controls.Add(Section("PairCard", pairing), 0, 4);

            TableLayoutPanel usage = DesktopStyle.Grid(6, 1);
            _shortcutHint = new ShortcutKeysLabel();
            _edgeHint = DesktopStyle.Title("", 11);
            _edgeHint.Name = "SwitchInstructions";
            usage.Controls.Add(DesktopStyle.Caption("切换快捷键", true), 0, 0);
            usage.Controls.Add(_shortcutHint, 0, 1);
            usage.Controls.Add(DesktopStyle.Caption("屏幕边缘", true), 0, 2);
            usage.Controls.Add(_edgeHint, 0, 3);
            usage.Controls.Add(DesktopStyle.Caption("紧急返回电脑", true), 0, 4);
            usage.Controls.Add(new ShortcutKeysLabel { Text = "Ctrl+Alt+Esc" }, 0, 5);
            for (int row = 1; row < 6; row += 2)
                usage.GetControlFromPosition(0, row).Margin = new Padding(0, 0, 0, 20);
            sections.Controls.Add(Section("UsageCard", usage), 0, 5);

            TableLayoutPanel feedback = DesktopStyle.Grid(2, 1);
            _status = DesktopStyle.Caption("", true);
            _status.Name = "ConnectionStatus";
            _status.TextChanged += delegate {
                _status.Visible = _status.Text.Length > 0 && !_connection.Snapshot().Desired;
            };
            _sessionNote = DesktopStyle.Caption("", true);
            feedback.Controls.Add(_status, 0, 0);
            feedback.Controls.Add(_sessionNote, 0, 1);
            page.Controls.Add(feedback, 0, 2);
            TableLayoutPanel actions = DesktopStyle.Grid(8, 1);
            actions.Controls.Add(new ActionButton("PairBack", "返回连接", false, delegate { ShowPairing(false); })
                { Dock = DockStyle.Top }, 0, 0);
            _pairButton = MainAction("PairDevice", "配对", delegate { Pair(); });
            actions.Controls.Add(_pairButton, 0, 1);
            actions.Controls.Add(MainAction("CancelPair", "取消配对", delegate { _connection.CancelPair(); }), 0, 2);
            actions.Controls.Add(MainAction("ConnectDevice", "连接", delegate { Connect(); }), 0, 3);
            actions.Controls.Add(new ActionButton("DisconnectDevice", "断开连接", false, delegate {
                bool wasReady = _connection.Snapshot().Ready;
                _connection.Disconnect();
                _status.Text = wasReady ? "已断开，自动重连已停止。" : "";
                RenderState();
                if (_wifiMode.Checked && _devices.SelectedIndex == 0) _endpoint.Focus();
                else _devices.Focus();
                if (_knownDevices.Count == 0) RefreshDevices();
            }) { Dock = DockStyle.Top }, 0, 4);
            actions.Controls.Add(MainAction("RetryConnection", "重试", delegate {
                _status.Text = "";
                _connection.Retry();
                RenderState();
            }), 0, 5);
            actions.Controls.Add(MainAction("ControlAndroid", "控制 Android", delegate {
                EventHandler requested = ControlAndroidRequested;
                if (requested != null) requested(this, EventArgs.Empty);
                RenderState();
            }), 0, 6);
            actions.Controls.Add(MainAction("ReturnToComputer", "返回电脑", delegate {
                EventHandler requested = ReturnToComputerRequested;
                if (requested != null) requested(this, EventArgs.Empty);
                RenderState();
            }), 0, 7);
            page.Controls.Add(actions, 0, 3);

            _devices.SelectionChangeCommitted += delegate { _status.Text = ""; };
            _wifiMode.CheckedChanged += delegate { _status.Text = ""; FilterDevices(); };
            _devices.SelectedIndexChanged += delegate { if (_devices.SelectedIndex >= 0) RenderState(); };
            _connection.StateChanged += OnStateChanged;
            _connection.PairCompleted += OnPairCompleted;
            FormClosed += delegate
            {
                _statusTimer.Stop();
                _statusTimer.Dispose();
                _connection.StateChanged -= OnStateChanged;
                _connection.PairCompleted -= OnPairCompleted;
            };
            Shown += delegate { if (!_connection.IsDirect) RefreshDevices(); };
            _statusTimer = new System.Windows.Forms.Timer { Interval = 250 };
            _statusTimer.Tick += delegate { RenderState(); };
            _statusTimer.Start();
            FilterDevices();
        }

        Control Named(string name) { return Controls.Find(name, true)[0]; }

        internal void RenderState()
        {
            RenderState(_connection.Snapshot());
        }

        internal void RenderState(ConnectionSnapshot state)
        {
            bool controlling = state.Ready && _isControlling();
            bool wireless = _wifiMode.Checked;
            bool direct = state.Mode == "WirelessTls";
            bool waitingForNetwork = direct && state.Status.Contains("等待重新连接");
            string deviceName = state.Device;
            foreach (AdbDevice device in _knownDevices)
                if (device.Serial == state.Device && device.Model.Length > 0)
                    deviceName = device.Model + " · " + device.Serial;
            bool setup = !state.Ready && !state.Desired;
            bool manualAddress = wireless && _devices.SelectedIndex <= 0;
            bool pairing = setup && manualAddress && _showPairing;
            _heading.Text = state.Ready ? "键鼠共享" : pairing ? "配对新设备" : setup ? "连接设备" : "连接进度";
            if (state.Ready) _summary.Text = controlling ? "正在控制 Android" : "当前控制电脑";
            else if (waitingForNetwork && state.Desired) _summary.Text = "等待重新连接";
            else if (state.Desired) _summary.Text = state.Error.Length > 0 ? "连接未完成" : "正在连接设备";
            else _summary.Text = pairing ? "等待配对" : "未连接设备";
            _diagram.SetState(_config.PhoneOnLeft, state.Ready, controlling);
            _instructions.Text = state.Ready
                ? (direct ? "独立 Wi-Fi" : "USB") + "   /   " + deviceName
                : state.Desired ? (direct ? "独立 Wi-Fi" : "USB 传输")
                : pairing ? "在「无线调试」中选择\n「使用配对码配对设备」"
                : wireless ? "电脑和 Android 需连接到同一局域网。" : "连接 USB 线后，在 Android 上允许调试。";
            string side = (_config.PhoneOnLeft != controlling) ? "左侧" : "右侧";
            _shortcutHint.Text = _switchingAvailable() ? _config.SwitchHotkey.ToString()
                : "暂不可用，请关闭设置或检查快捷键";
            _edgeHint.Text = _config.EdgeMode == EdgeSwitchMode.Off ? "贴边切换已关闭"
                : side + (_config.EdgeMode == EdgeSwitchMode.Double ? "双次贴边（两次之间先退回屏内）" : "单次贴边");
            _errorDetails.Text = state.Error;
            Named("ErrorCard").Visible = !state.Ready && state.Error.Length > 0;
            Named("DeviceCard").Visible = setup && !pairing;
            Named("ControlAndroid").Visible = state.Ready && !controlling;
            Named("ControlAndroid").Enabled = ControlAndroidRequested != null && _canControlAndroid();
            _usbMode.Enabled = _wifiMode.Enabled = _devices.Enabled = !state.Pairing;

            Named("RefreshDevices").Enabled = !_refreshing && !state.Pairing;
            Named("ShowPairing").Enabled = !state.Pairing;
            Named("PairBack").Visible = pairing && !state.Pairing;
            Named("ReturnToComputer").Visible = controlling;
            Named("UsageCard").Visible = state.Ready;
            Named("ConnectionCard").Visible = setup && manualAddress && !pairing;
            Named("PairCard").Visible = pairing;
            _pairButton.Visible = pairing && !state.Pairing;
            Named("ConnectDevice").Visible = setup && !pairing;
            _pairIp.ReadOnly = _pairPort.ReadOnly = _pairCode.ReadOnly = state.Pairing;
            Named("ConnectDevice").Enabled = setup && !state.Pairing && !state.Attempting;
            Named("RetryConnection").Visible = state.Desired && !state.Ready && !state.Attempting && (state.Error.Length > 0 || waitingForNetwork);
            Named("RetryConnection").Text = direct ? "重新启动连接" : "重试";
            Named("Progress").Visible = state.Desired && !state.Ready && state.Attempting;
            Named("DisconnectDevice").Visible = state.Ready || state.Desired;
            Named("DisconnectDevice").Text = state.Ready ? "断开连接"
                : state.Error.Length > 0 || waitingForNetwork ? "停止重试并修改连接" : "停止连接";
            _pairButton.Enabled = wireless && !state.Pairing && !state.Ready;
            Named("CancelPair").Visible = pairing && state.Pairing;
            AcceptButton = pairing ? _pairButton : setup ? (Button)Named("ConnectDevice") : null;
            _status.Visible = setup && _status.Text.Length > 0;
            _sessionNote.Visible = !setup;
            if (state.Ready) _sessionNote.Text = direct
                ? "可拔下 USB 线。请保持 Android 的 USB 调试开启。"
                : "关闭窗口后，键鼠共享仍在托盘运行。";
            else if (state.Desired) _sessionNote.Text = state.Error.Length > 0
                ? "可修改设备或连接地址后再试。" : state.Status;
            _chooseAdb.Enabled = setup && !state.Pairing;
            Named("MoreActions").Enabled = !state.Pairing;
        }

        static Panel Section(string name, TableLayoutPanel content)
        {
            Panel section = new Panel { Name = name, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
            section.Controls.Add(content);
            return section;
        }

        static Button MainAction(string name, string caption, EventHandler click)
        {
            return new ActionButton(name, caption, true, click) { Dock = DockStyle.Top, Height = 46 };
        }

        void ShowPairing(bool show)
        {
            _showPairing = show;
            _status.Text = "";
            RenderState();
            _viewport.AutoScrollPosition = Point.Empty;
            if (show) _pairIp.Focus();
            else
            {
                _pairCode.Clear();
                _endpoint.Focus();
            }
        }

        void OnStateChanged(string value)
        {
            try { BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) RenderState(); }); }
            catch (Exception) { }
        }

        void OnPairCompleted(bool success, string message)
        {
            string pairedIp = _lastPairIp;
            try { BeginInvoke((MethodInvoker)delegate
            {
                if (IsDisposed) return;
                _status.Text = message;
                if (!success) { _pairCode.Focus(); return; }
                _devices.SelectedIndex = 0;
                string currentAddress = _endpoint.Text.Trim();
                WirelessEndpoint parsed;
                if (!WirelessEndpoint.TryParse(currentAddress, out parsed) || parsed.Address != pairedIp)
                    _endpoint.Text = pairedIp;
                _pairJustCompleted = true;
                _showPairing = false;
                RenderState();
                _endpoint.Focus();
                _endpoint.SelectionStart = _endpoint.Text.Length;
                RefreshDevices();
            }); }
            catch (Exception) { }
        }

        void RefreshDevices()
        {
            if (_refreshing) return;
            _refreshing = true;
            Named("RefreshDevices").Enabled = false;
            _status.Text = "正在刷新设备…";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string version = _connection.AdbVersion();
                List<AdbDevice> devices = _connection.Devices();
                try { BeginInvoke((MethodInvoker)delegate
                {
                    _refreshing = false;
                    if (IsDisposed) return;
                    _knownDevices = devices;
                    FilterDevices();
                    if (_status.Text == "正在刷新设备…" || _pairJustCompleted)
                    {
                        if (version.StartsWith("ADB 不可用"))
                            _status.Text = "ADB 不可用。请在「更多」中选择 ADB 程序。";
                        else if (_pairJustCompleted)
                            _status.Text = "配对完成，请补上无线调试首页的连接端口。";
                        else if (!_wifiMode.Checked && _devices.Items.Count == 1)
                            _status.Text = "未检测到设备，请检查 USB 连接和调试授权。";
                        else _status.Text = "";
                    }
                    _pairJustCompleted = false;
                    _adbInfo.Text = "ADB: " + version + " · " + _connection.AdbPath;
                }); }
                catch (Exception) { _refreshing = false; }
            });
        }

        void FilterDevices()
        {
            string previous = (_devices.SelectedItem as DeviceChoice) == null ? ""
                : ((DeviceChoice)_devices.SelectedItem).Serial;
            bool wireless = _wifiMode.Checked;
            _devices.BeginUpdate();
            _devices.Items.Clear();
            _devices.Items.Add(new DeviceChoice("", wireless ? "使用下方连接地址" : "自动选择 USB 设备"));
            foreach (AdbDevice device in _knownDevices)
            {
                if (!wireless && !device.IsUsb) continue;
                _devices.Items.Add(new DeviceChoice(device.Serial,
                    device.Serial + (device.Model.Length > 0 ? "  ·  " + device.Model : "")
                    + (wireless && device.IsUsb ? " · USB 启动" : "")
                    + (device.IsOnline ? "" : device.State == "unauthorized" ? " · 请在手机允许 USB 调试" : " · 设备离线")));
            }
            _devices.SelectedIndex = 0;
            for (int i = 1; i < _devices.Items.Count; i++)
                if (((DeviceChoice)_devices.Items[i]).Serial == previous) _devices.SelectedIndex = i;
            _devices.EndUpdate();
            _endpoint.Enabled = wireless;
            _pairIp.Enabled = wireless;
            _pairPort.Enabled = wireless;
            _pairCode.Enabled = wireless;
            _pairButton.Enabled = wireless;
            RenderState();
        }

        static bool TryParsePairIp(string text, out IPAddress address)
        {
            address = null;
            WirelessEndpoint endpoint;
            if (String.IsNullOrEmpty(text) || text.IndexOf(':') >= 0
                || !WirelessEndpoint.TryParse(text + ":1", out endpoint)
                || !IPAddress.TryParse(endpoint.Address, out address)
                || address.ToString() != endpoint.Address)
            { address = null; return false; }
            return true;
        }

        void Pair()
        {
            string code = _pairCode.Text;
            if (code == null || code.Length != 6)
            { _status.Text = "配对码需要六位数字"; _pairCode.Focus(); return; }
            foreach (char c in code) if (c < '0' || c > '9')
            { _status.Text = "配对码需要六位数字"; return; }
            IPAddress address;
            if (!TryParsePairIp(_pairIp.Text.Trim(), out address))
            { _status.Text = "请输入有效的配对 IPv4 地址"; _pairIp.Focus(); return; }
            WirelessEndpoint endpoint;
            if (!WirelessEndpoint.TryParse(address + ":" + _pairPort.Text.Trim(), out endpoint))
            { _status.Text = "请输入 Android 配对弹窗中的端口（1–65535）"; _pairPort.Focus(); return; }
            try
            {
                _pairCode.Clear();
                _lastPairIp = address.ToString();
                _pairJustCompleted = false;
                _connection.Pair(endpoint.ToString(), code);
                _status.Text = "正在配对…";
                RenderState();
            }
            catch (Exception ex) { _status.Text = ex.Message; }
        }

        void BrowseAdb()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Filter = "Android Debug Bridge (adb.exe)|adb.exe|可执行文件 (*.exe)|*.exe";
                dialog.Title = "选择 Android platform-tools 中的 adb.exe";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string path = dialog.FileName;
                _status.Text = "正在检查 ADB…";
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string error = null;
                    try { _connection.SelectAdbPath(path); }
                    catch (Exception ex) { error = ex.Message; }
                    try { BeginInvoke((MethodInvoker)delegate
                    {
                        if (IsDisposed) return;
                        if (error != null) _status.Text = error;
                        else RefreshDevices();
                    }); }
                    catch (Exception) { }
                });
            }
        }

        void Connect()
        {
            try
            {
                DeviceChoice choice = _devices.SelectedItem as DeviceChoice;
                string serial = choice == null ? "" : choice.Serial;
                bool wireless = _wifiMode.Checked;
                foreach (AdbDevice device in _knownDevices)
                    if (device.Serial == serial && !device.IsOnline)
                    {
                        _status.Text = device.State == "unauthorized"
                            ? "请在手机上允许 USB 调试，然后刷新设备。" : "设备离线，请检查连接后刷新设备。";
                        return;
                    }
                string endpoint = "";
                if (wireless && serial.Length == 0)
                {
                    WirelessEndpoint parsed;
                    if (!WirelessEndpoint.TryParse(_endpoint.Text.Trim(), out parsed))
                    { _status.Text = "请输入 Android 无线调试首页的 IP:连接端口"; _endpoint.Focus(); return; }
                    endpoint = parsed.ToString();
                }
                _connection.Connect(wireless ? "WirelessTls" : "Usb", serial, endpoint);
                _status.Text = "连接请求已提交。";
                RenderState();
            }
            catch (Exception ex) { _status.Text = ex.Message; }
        }

        void Forget()
        {
            if (MessageBox.Show(this, "清除保存的设备记录？ADB 授权仍需在 Android 上撤销。",
                "忘记设备", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            _connection.Forget();
            _showPairing = false;
            _endpoint.Clear();
            _pairIp.Clear();
            _pairPort.Clear();
            _pairCode.Clear();
            _usbMode.Checked = true;
            _devices.SelectedIndex = 0;
            _status.Text = "设备记录已清除。";
        }
    }
}
