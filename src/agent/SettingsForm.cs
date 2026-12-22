using System;
using System.Drawing;
using System.Windows.Forms;

namespace PcKvm
{
    /// <summary>
    /// 设置对话框。托盘右键「设置…」打开。
    ///
    /// 为什么是对话框而不是托盘菜单项：鼠标速度通过滑块调节，
    /// 菜单项的「速度 +」「速度 −」做不到这一点。
    ///
    /// 滑块内部用整数 10–300 表示 0.10–3.00；拖动后吸附到 0.05 的整数倍（与 spec 一致）。
    /// </summary>
    public class SettingsForm : Form
    {
        const int MinHundredths = 10;    // 0.10
        const int MaxHundredths = 300;   // 3.00
        const int StepHundredths = 5;    // 0.05

        readonly TrackBar _speed;
        readonly Label _speedValue;
        readonly RadioButton _left;
        readonly RadioButton _right;
        readonly CheckBox _killAdb;
        readonly ComboBox _edgeMode;
        readonly TextBox _hotkeyInput;
        readonly Label _hotkeyError;
        readonly Func<HotkeyBinding, bool> _trySwitchHotkey;
        HotkeyBinding _selectedHotkey;

        public double MouseSensitivity { get; private set; }
        public bool PhoneOnLeft { get; private set; }
        public bool AllowKillAdb { get; private set; }
        public EdgeSwitchMode EdgeMode { get; private set; }
        public HotkeyBinding SwitchHotkey { get; private set; }
        public bool ConnectAfterApply { get; private set; }

        public SettingsForm(Config current, Func<HotkeyBinding, bool> trySwitchHotkey)
        {
            _trySwitchHotkey = trySwitchHotkey;
            _selectedHotkey = current.SwitchHotkey;
            Text = "PC-KVM · 使用偏好";
            TableLayoutPanel root = DesktopStyle.Window(this);
            DeviceDiagram preview = new DeviceDiagram();
            TableLayoutPanel sidebar = DeviceDiagram.Sidebar(preview, DesktopStyle.Title("设备位置", 15),
                DesktopStyle.Caption("Android 在显示器的哪一侧？", true));
            _left = new ChoiceButton("PhoneLeft", "左侧");
            _right = new ChoiceButton("PhoneRight", "右侧");
            _left.Checked = current.PhoneOnLeft;
            _right.Checked = !current.PhoneOnLeft;
            preview.SetState(_left.Checked, true, false);
            _left.CheckedChanged += delegate { preview.SetState(_left.Checked, true, false); };
            sidebar.RowCount++;
            sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            TableLayoutPanel position = DesktopStyle.Segments(_left, _right);
            position.Name = "设备位置";
            position.Margin = new Padding(4, 18, 0, 0);
            sidebar.Controls.Add(position, 0, 4);
            root.Controls.Add(sidebar, 0, 0);

            TableLayoutPanel page = DesktopStyle.Stack(3, 1);
            root.Controls.Add(page, 1, 0);
            Label heading = DesktopStyle.Title("使用偏好", 17);
            heading.Margin = new Padding(0, 4, 0, 18);
            page.Controls.Add(heading, 0, 0);
            TableLayoutPanel sections = DesktopStyle.Grid(3, 1);
            page.Controls.Add(DesktopStyle.Scroll("SettingsViewport", sections), 0, 1);

            TableLayoutPanel speed = DesktopStyle.Grid(2, 2);
            speed.Name = "鼠标速度";
            speed.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            speed.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            speed.Controls.Add(DesktopStyle.Caption("指针速度"), 0, 0);
            _speedValue = DesktopStyle.Title("", 10);
            _speedValue.ForeColor = DesktopStyle.Accent;
            speed.Controls.Add(_speedValue, 1, 0);
            _speed = new TrackBar { Minimum = MinHundredths, Maximum = MaxHundredths,
                SmallChange = StepHundredths, LargeChange = StepHundredths * 4,
                TickStyle = TickStyle.None, Dock = DockStyle.Top, AccessibleName = "指针速度",
                AutoSize = false, Height = 32, BackColor = Color.White, Margin = Padding.Empty };
            _speed.Value = Math.Max(MinHundredths, Math.Min(MaxHundredths, (int)Math.Round(current.MouseSensitivity * 100)));
            _speed.ValueChanged += delegate { OnSpeedChanged(); };
            speed.Controls.Add(_speed, 0, 1);
            speed.SetColumnSpan(_speed, 2);
            sections.Controls.Add(speed, 0, 0);

            TableLayoutPanel switching = DesktopStyle.Grid(4, 2);
            switching.Name = "切换方式";
            switching.Margin = new Padding(0, 12, 0, 4);
            switching.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            switching.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _edgeMode = new ComboBox { Name = "EdgeSwitchMode", DropDownStyle = ComboBoxStyle.DropDownList };
            _edgeMode.Items.AddRange(new object[] { "关闭", "单次贴边", "双次贴边" });
            _edgeMode.SelectedIndex = (int)current.EdgeMode;
            Label edgeLabel = DesktopStyle.Caption("贴边切换");
            edgeLabel.Margin = new Padding(0, 11, 20, 0);
            switching.Controls.Add(edgeLabel, 0, 0);
            switching.Controls.Add(DesktopStyle.Field(_edgeMode, "贴边切换"), 1, 0);
            Label shortcut = DesktopStyle.Caption("切换快捷键");
            shortcut.Margin = new Padding(0, 23, 20, 0);
            switching.Controls.Add(shortcut, 0, 1);
            _hotkeyInput = new TextBox { ReadOnly = true, BackColor = Color.White, Text = _selectedHotkey.ToString() };
            Panel input = DesktopStyle.Field(_hotkeyInput, "切换快捷键");
            input.Margin = new Padding(0, 12, 0, 8);
            switching.Controls.Add(input, 1, 1);
            _hotkeyInput.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Tab && !e.Control && !e.Alt) return;
                CaptureShortcut(e.KeyData);
                e.SuppressKeyPress = true;
            };
            _hotkeyInput.PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e)
            {
                e.IsInputKey = e.KeyCode != Keys.Tab || e.Control || e.Alt;
            };
            Label hint = DesktopStyle.Caption("点击输入框，按含 Ctrl 或 Alt 的组合键。", true);
            switching.Controls.Add(hint, 0, 2);
            switching.SetColumnSpan(hint, 2);
            _hotkeyError = DesktopStyle.Caption("");
            _hotkeyError.ForeColor = Color.Firebrick;
            _hotkeyError.Visible = false;
            _hotkeyError.TextChanged += delegate { _hotkeyError.Visible = _hotkeyError.Text.Length > 0; };
            switching.Controls.Add(_hotkeyError, 0, 3);
            switching.SetColumnSpan(_hotkeyError, 2);
            sections.Controls.Add(switching, 0, 1);

            TableLayoutPanel recovery = DesktopStyle.Grid(2, 1);
            recovery.Name = "断联恢复";
            recovery.Margin = new Padding(0, 12, 0, 0);
            _killAdb = new CheckBox { Text = "恢复连接失败时允许结束 ADB 进程", AutoSize = true,
                Checked = current.AllowKillAdb, Margin = new Padding(0, 0, 0, 5) };
            recovery.Controls.Add(_killAdb, 0, 0);
            recovery.Controls.Add(DesktopStyle.Caption("这会中断其他工具的 ADB 连接。", true), 0, 1);
            sections.Controls.Add(recovery, 0, 2);

            TableLayoutPanel footer = DesktopStyle.Grid(1, 3);
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
            Button openConnection = new ActionButton("OpenConnection", "保存并返回连接", false, delegate {
                if (!ReadBack()) return;
                ConnectAfterApply = true;
                Finish(DialogResult.OK);
            }) { Dock = DockStyle.Top };
            Button ok = new ActionButton("SaveSettings", "保存设置", true, delegate {
                if (ReadBack()) Finish(DialogResult.OK);
            }) { Dock = DockStyle.Top };
            Button cancel = new ActionButton("CancelSettings", "取消", false, delegate {
                Finish(DialogResult.Cancel);
            }) { Dock = DockStyle.Top, DialogResult = DialogResult.Cancel };
            footer.Controls.Add(openConnection, 0, 0);
            footer.Controls.Add(cancel, 1, 0);
            footer.Controls.Add(ok, 2, 0);
            page.Controls.Add(footer, 0, 2);
            AcceptButton = ok;
            CancelButton = cancel;

            OnSpeedChanged();   // 初始显示数值
        }

        void Finish(DialogResult result)
        {
            DialogResult = result;
            // ShowDialog closes itself after DialogResult is set; a modeless form needs
            // an explicit Close so its FormClosed handler can apply the settings.
            if (!Modal) Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_hotkeyInput != null && _hotkeyInput.Focused
                && (keyData & (Keys.Control | Keys.Alt)) != 0)
            {
                CaptureShortcut(keyData);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void CaptureShortcut(Keys keyData)
        {
            HotkeyBinding binding;
            if (HotkeyBinding.TryFromKeyData(keyData, out binding))
            {
                _selectedHotkey = binding;
                _hotkeyInput.Text = binding.ToString();
                _hotkeyError.Text = "";
            }
            else
            {
                Keys key = keyData & Keys.KeyCode;
                if (key != Keys.ControlKey && key != Keys.ShiftKey && key != Keys.Menu)
                    _hotkeyError.Text = "需包含 Ctrl 或 Alt，且不能使用 Esc。";
            }
        }

        void OnSpeedChanged()
        {
            int v = _speed.Value;
            // 吸附到 0.05 的整数倍（spec 的步进要求）。重赋值会再触发一次 ValueChanged，
            // 那一轮 v 已等于吸附值、直接走下面的显示逻辑，不会无限递归。
            int snapped = ((v + (StepHundredths / 2)) / StepHundredths) * StepHundredths;
            if (snapped < MinHundredths) snapped = MinHundredths;
            if (snapped > MaxHundredths) snapped = MaxHundredths;
            if (snapped != v) { _speed.Value = snapped; return; }
            _speedValue.Text = ((double)v / 100.0).ToString("F2") + " ×";
        }

        bool ReadBack()
        {
            if (_trySwitchHotkey != null && !_trySwitchHotkey(_selectedHotkey))
            {
                _hotkeyInput.Focus();
                _hotkeyError.Text = "快捷键已被占用，请换一个组合。";
                return false;
            }
            _hotkeyError.Text = "";
            MouseSensitivity = (double)_speed.Value / 100.0;
            PhoneOnLeft = _left.Checked;
            AllowKillAdb = _killAdb.Checked;
            EdgeMode = (EdgeSwitchMode)_edgeMode.SelectedIndex;
            SwitchHotkey = _selectedHotkey;
            return true;
        }
    }

}
