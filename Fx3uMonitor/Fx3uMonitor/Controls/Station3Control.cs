using Fx3uMonitor.Communication;
using Fx3uMonitor.Station3;

namespace Fx3uMonitor.Controls;

/// <summary>
/// 機電整合丙級第三題（方向判別與姿勢調整）專屬監控與手動控制分頁。
/// </summary>
public sealed class Station3Control : UserControl
{
    private readonly Station3StateTracker _tracker = new();
    private readonly Label[] _stepLabels = new Label[Station3StateTracker.StepNames.Length];

    private bool[] _lastYStates = new bool[Fx3uProtocol.PointCount];
    private bool _isConnected;
    private bool _isBusy;

    private Panel _modeBannerPanel = null!;
    private Label _modeBannerLabel = null!;
    private Label _homeStatusLabel = null!;
    private Panel _redLampIndicator = null!;
    private Panel _yellowLampIndicator = null!;
    private Panel _greenLampIndicator = null!;

    private Label _liveDirectionValueLabel = null!;
    private Label _latchedDirectionValueLabel = null!;
    private Label _pusherStateLabel = null!;
    private Label _rotaryStateLabel = null!;
    private Label _liftStateLabel = null!;
    private Label _vacuumStateLabel = null!;
    private CheckBox _invertDirectionCheckBox = null!;

    private Label _emsLockHintLabel = null!;
    private Button _btnY0Toggle = null!;
    private Button _btnY3Toggle = null!;
    private Button _btnY4Toggle = null!;
    private Button _btnRotaryZero = null!;
    private Button _btnY5Toggle = null!;
    private Button _btnY6Toggle = null!;
    private Button _btnY7Toggle = null!;

    private Label _totalCountLabel = null!;
    private Label _leftCountLabel = null!;
    private Label _rightCountLabel = null!;
    private Button _resetCountButton = null!;

    private Label _sequenceStatusLabel = null!;
    private Button _btnStartSingle = null!;
    private Button _btnStartContinuous = null!;
    private Button _btnStartStepTune = null!;
    private Button _btnStartHoming = null!;
    private Button _btnStopSequence = null!;

    private bool _sequenceRunning;
    private SequenceRunMode _sequenceMode = SequenceRunMode.None;
    private bool _pausedAtTuneMarker;

    public event Func<int, bool, Task>? ForceYRequested;
    public event Func<Task>? RotaryZeroRequested;
    public event Action? StartHomingRequested;
    public event Action? StartSingleCycleRequested;
    public event Action? StartContinuousCycleRequested;
    public event Action? StartOrAdvanceStepTuneRequested;
    public event Func<Task>? StopSequenceRequested;
    public event Action<bool>? InvertDirectionChanged;

    public bool InvertDirectionSensor => _invertDirectionCheckBox.Checked;

    public Station3Control()
    {
        InitializeComponent();
        ResetView();
    }

    public void SetConnectionState(bool connected)
    {
        _isConnected = connected;
        if (!connected)
        {
            ResetView();
        }
        else
        {
            UpdateManualButtonsEnabled(canManualOperate: false);
        }
    }

    public Station3Snapshot UpdateFromPlc(bool[] xStates, bool[] yStates, SequenceRunMode activeSequenceMode = SequenceRunMode.None)
    {
        _lastYStates = (bool[])yStates.Clone();
        Station3Snapshot snapshot = _tracker.Update(xStates, yStates, activeSequenceMode);
        ApplySnapshot(snapshot, xStates, yStates);
        return snapshot;
    }

    public void ResetView()
    {
        _lastYStates = new bool[Fx3uProtocol.PointCount];
        _modeBannerPanel.BackColor = Color.FromArgb(72, 78, 88);
        _modeBannerLabel.Text = "機台模式：尚未連線 PLC";
        _homeStatusLabel.Text = "原點狀態：--";
        _homeStatusLabel.ForeColor = Color.Gainsboro;

        SetIndicatorColor(_redLampIndicator, false, Color.Crimson);
        SetIndicatorColor(_yellowLampIndicator, false, Color.Gold);
        SetIndicatorColor(_greenLampIndicator, false, Color.LimeGreen);

        _liveDirectionValueLabel.Text = "--";
        _latchedDirectionValueLabel.Text = "待判別";
        _pusherStateLabel.Text = "--";
        _rotaryStateLabel.Text = "--";
        _liftStateLabel.Text = "--";
        _vacuumStateLabel.Text = "--";

        HighlightStep(-1);
        UpdateManualButtonsEnabled(canManualOperate: false);
        _emsLockHintLabel.Text = "請先連線 PLC 後再操作手動測試。";
        _emsLockHintLabel.ForeColor = Color.DimGray;
    }

    private void InitializeComponent()
    {
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(245, 247, 250);
        Padding = new Padding(8);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        root.Controls.Add(BuildBannerPanel(), 0, 0);

        var bodyGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 8, 0, 0)
        };
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));

        bodyGrid.Controls.Add(BuildLeftStatusColumn(), 0, 0);
        bodyGrid.Controls.Add(BuildRightControlColumn(), 1, 0);

        root.Controls.Add(bodyGrid, 0, 1);
        Controls.Add(root);
    }

    private Control BuildBannerPanel()
    {
        _modeBannerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = Color.FromArgb(72, 78, 88),
            Padding = new Padding(12, 8, 12, 8)
        };

        _modeBannerLabel = new Label
        {
            Text = "機台模式：尚未連線 PLC",
            ForeColor = Color.White,
            Font = new Font(Font.FontFamily, 11f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(12, 8)
        };

        _homeStatusLabel = new Label
        {
            Text = "原點狀態：--",
            ForeColor = Color.Gainsboro,
            Font = new Font(Font.FontFamily, 9f, FontStyle.Regular),
            AutoSize = true,
            Location = new Point(12, 32)
        };

        var lampsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };

        _redLampIndicator = CreatePanelLampBadge("RL (Y15)", lampsPanel);
        _yellowLampIndicator = CreatePanelLampBadge("YL (Y16)", lampsPanel);
        _greenLampIndicator = CreatePanelLampBadge("GL (Y17)", lampsPanel);

        _modeBannerPanel.Controls.Add(_modeBannerLabel);
        _modeBannerPanel.Controls.Add(_homeStatusLabel);
        _modeBannerPanel.Controls.Add(lampsPanel);
        return _modeBannerPanel;
    }

    private static Panel CreatePanelLampBadge(string text, FlowLayoutPanel container)
    {
        var badge = new Panel
        {
            Width = 84,
            Height = 26,
            Margin = new Padding(6, 0, 0, 0),
            BackColor = Color.FromArgb(45, 48, 54)
        };

        var dot = new Panel
        {
            Size = new Size(14, 14),
            Location = new Point(8, 6),
            BackColor = Color.FromArgb(70, 74, 82)
        };

        var label = new Label
        {
            Text = text,
            ForeColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 8.25f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(26, 5)
        };

        badge.Controls.Add(dot);
        badge.Controls.Add(label);
        container.Controls.Add(badge);
        return dot;
    }

    private Control BuildLeftStatusColumn()
    {
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 6, 0)
        };
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var postureGroup = new GroupBox
        {
            Text = "工件方向與機構姿勢狀態",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(10)
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 7
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        _liveDirectionValueLabel = AddStatusRow(grid, 0, "X10 即時感測：");
        _latchedDirectionValueLabel = AddStatusRow(grid, 1, "本循環鎖存方向：");
        _pusherStateLabel = AddStatusRow(grid, 2, "推料缸 (A)：");
        _rotaryStateLabel = AddStatusRow(grid, 3, "迴轉缸 (B)：");
        _liftStateLabel = AddStatusRow(grid, 4, "升降模組 (D)：");
        _vacuumStateLabel = AddStatusRow(grid, 5, "真空吸盤 (C)：");

        _invertDirectionCheckBox = new CheckBox
        {
            Text = "反轉 X10 方向感測極性",
            AutoSize = true,
            Margin = new Padding(0, 6, 0, 0)
        };
        _invertDirectionCheckBox.CheckedChanged += (_, _) =>
        {
            _tracker.InvertDirectionSensor = _invertDirectionCheckBox.Checked;
            InvertDirectionChanged?.Invoke(_invertDirectionCheckBox.Checked);
        };
        grid.Controls.Add(_invertDirectionCheckBox, 1, 6);

        postureGroup.Controls.Add(grid);

        var stepGroup = new GroupBox
        {
            Text = "自動循環步進階段",
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            Margin = new Padding(0, 8, 0, 0)
        };

        var stepList = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = Station3StateTracker.StepNames.Length
        };

        for (int i = 0; i < Station3StateTracker.StepNames.Length; i++)
        {
            stepList.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / Station3StateTracker.StepNames.Length));
            var lbl = new Label
            {
                Text = Station3StateTracker.StepNames[i],
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 2, 0, 2)
            };
            _stepLabels[i] = lbl;
            stepList.Controls.Add(lbl, 0, i);
        }

        stepGroup.Controls.Add(stepList);
        stack.Controls.Add(postureGroup, 0, 0);
        stack.Controls.Add(stepGroup, 0, 1);
        return stack;
    }

    private Control BuildRightControlColumn()
    {
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(6, 0, 0, 0)
        };
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 60f));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 40f));

        var sequenceGroup = BuildSequenceStartGroup();

        var manualGroup = new GroupBox
        {
            Text = "手動單動測試 (受 X17 EMS 急停互鎖)",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };

        var manualLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5
        };
        manualLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        manualLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        manualLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        manualLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
        manualLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
        manualLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
        manualLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));

        _emsLockHintLabel = new Label
        {
            Text = "請先連線 PLC 後再操作手動測試。",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 6)
        };
        manualLayout.Controls.Add(_emsLockHintLabel, 0, 0);
        manualLayout.SetColumnSpan(_emsLockHintLabel, 2);

        _btnY0Toggle = CreateManualButton("推料缸 Y0 (OFF)", async () => await ToggleYAsync(Station3IoMap.Y0_PusherExtend));
        _btnY7Toggle = CreateManualButton("升降馬達 Y7 (OFF)", async () => await ToggleYAsync(Station3IoMap.Y7_LiftMotor));
        _btnY3Toggle = CreateManualButton("迴轉 +90° Y3 (OFF)", async () => await ToggleYAsync(Station3IoMap.Y3_RotaryB1));
        _btnY4Toggle = CreateManualButton("迴轉 -90° Y4 (OFF)", async () => await ToggleYAsync(Station3IoMap.Y4_RotaryB2));
        _btnY5Toggle = CreateManualButton("真空吸取 Y5 (OFF)", async () => await ToggleYAsync(Station3IoMap.Y5_VacuumSuction));
        _btnY6Toggle = CreateManualButton("真空放料 Y6 (OFF)", async () => await ToggleYAsync(Station3IoMap.Y6_VacuumRelease));
        _btnRotaryZero = CreateManualButton("迴轉至 0° 排料 (Y3+Y4 同時 ON)", async () => await ExecuteRotaryZeroAsync());

        manualLayout.Controls.Add(_btnY0Toggle, 0, 1);
        manualLayout.Controls.Add(_btnY7Toggle, 1, 1);
        manualLayout.Controls.Add(_btnY3Toggle, 0, 2);
        manualLayout.Controls.Add(_btnY4Toggle, 1, 2);
        manualLayout.Controls.Add(_btnY5Toggle, 0, 3);
        manualLayout.Controls.Add(_btnY6Toggle, 1, 3);
        manualLayout.Controls.Add(_btnRotaryZero, 0, 4);
        manualLayout.SetColumnSpan(_btnRotaryZero, 2);

        manualGroup.Controls.Add(manualLayout);

        var countGroup = new GroupBox
        {
            Text = "循環完成計數統計 (C# 端即時累計)",
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            Margin = new Padding(0, 8, 0, 0)
        };

        var countGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4
        };
        countGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        countGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        countGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
        countGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
        countGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
        countGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));

        _totalCountLabel = AddStatusRow(countGrid, 0, "總完成數：");
        _leftCountLabel = AddStatusRow(countGrid, 1, "左側凹槽完成數：");
        _rightCountLabel = AddStatusRow(countGrid, 2, "右側凹槽完成數：");
        _totalCountLabel.Font = new Font(Font.FontFamily, 11f, FontStyle.Bold);
        _totalCountLabel.Text = "0";
        _leftCountLabel.Text = "0";
        _rightCountLabel.Text = "0";

        _resetCountButton = new Button
        {
            Text = "計數歸零",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 0)
        };
        _resetCountButton.Click += (_, _) =>
        {
            _tracker.ResetCounts();
            _totalCountLabel.Text = "0";
            _leftCountLabel.Text = "0";
            _rightCountLabel.Text = "0";
        };
        countGrid.Controls.Add(_resetCountButton, 0, 3);
        countGrid.SetColumnSpan(_resetCountButton, 2);

        countGroup.Controls.Add(countGrid);
        stack.Controls.Add(sequenceGroup, 0, 0);
        stack.Controls.Add(manualGroup, 0, 1);
        stack.Controls.Add(countGroup, 0, 2);
        return stack;
    }

    private Control BuildSequenceStartGroup()
    {
        var group = new GroupBox
        {
            Text = "全部動作啟動鍵 (自動序列控制 / 受 X17 急停互鎖)",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(10),
            Margin = new Padding(0, 0, 0, 8)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 4
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        _sequenceStatusLabel = new Label
        {
            Text = "動作狀態：待機中",
            AutoSize = true,
            ForeColor = Color.FromArgb(3, 105, 161),
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 6)
        };
        layout.Controls.Add(_sequenceStatusLabel, 0, 0);
        layout.SetColumnSpan(_sequenceStatusLabel, 2);

        _btnStartSingle = CreateSequenceButton("▶ 啟動單一循環", Color.FromArgb(14, 165, 233), () => StartSingleCycleRequested?.Invoke());
        _btnStartContinuous = CreateSequenceButton("▶ 啟動連續循環 (4 件)", Color.FromArgb(2, 132, 199), () => StartContinuousCycleRequested?.Invoke());
        _btnStartStepTune = CreateSequenceButton("▶ 指定調機 / 下一步 (#)", Color.FromArgb(245, 158, 11), () => StartOrAdvanceStepTuneRequested?.Invoke());
        _btnStartHoming = CreateSequenceButton("⌂ 執行原點復歸", Color.FromArgb(16, 185, 129), () => StartHomingRequested?.Invoke());
        _btnStopSequence = CreateSequenceButton("■ 停止動作", Color.Firebrick, async () =>
        {
            if (StopSequenceRequested is not null)
            {
                await StopSequenceRequested.Invoke();
            }
        });

        layout.Controls.Add(_btnStartSingle, 0, 1);
        layout.Controls.Add(_btnStartContinuous, 1, 1);
        layout.Controls.Add(_btnStartStepTune, 0, 2);
        layout.Controls.Add(_btnStartHoming, 1, 2);
        layout.Controls.Add(_btnStopSequence, 0, 3);
        layout.SetColumnSpan(_btnStopSequence, 2);

        group.Controls.Add(layout);
        return group;
    }

    private static Button CreateSequenceButton(string text, Color backColor, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            Margin = new Padding(3),
            Enabled = false,
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 8.75f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    public void SetSequenceRunnerState(bool isRunning, SequenceRunMode mode, bool isPausedAtTuneMarker, string statusText)
    {
        _sequenceRunning = isRunning;
        _sequenceMode = mode;
        _pausedAtTuneMarker = isPausedAtTuneMarker;
        _sequenceStatusLabel.Text = $"動作狀態：{statusText}";
        _btnStartStepTune.Text = isRunning && mode == SequenceRunMode.StepTune && isPausedAtTuneMarker
            ? "▶ 下一步 (# 繼續)"
            : "▶ 指定調機 / 下一步 (#)";
        UpdateManualButtonsEnabled(canManualOperate: !_emsLockHintLabel.Text.StartsWith("急停", StringComparison.Ordinal));
    }

    private static Label AddStatusRow(TableLayoutPanel grid, int row, string caption)
    {
        var title = new Label
        {
            Text = caption,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 4, 4)
        };
        var value = new Label
        {
            Text = "--",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold),
            Margin = new Padding(0, 4, 0, 4)
        };
        grid.Controls.Add(title, 0, row);
        grid.Controls.Add(value, 1, row);
        return value;
    }

    private static Button CreateManualButton(string text, Func<Task> onClick)
    {
        var btn = new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            Margin = new Padding(4),
            Enabled = false,
            UseVisualStyleBackColor = true
        };
        btn.Click += async (_, _) => await onClick();
        return btn;
    }

    private void ApplySnapshot(Station3Snapshot s, bool[] x, bool[] y)
    {
        _modeBannerLabel.Text = $"機台模式：{s.ModeDisplayText}";
        _modeBannerPanel.BackColor = s.IsEmergencyStopped
            ? Color.Firebrick
            : s.MachineMode == Station3MachineMode.Standby
                ? Color.SeaGreen
                : s.MachineMode is Station3MachineMode.HomingIdle or Station3MachineMode.HomingRunning
                    ? Color.DarkGoldenrod
                    : Color.SteelBlue;

        _homeStatusLabel.Text = s.IsAtHome ? "原點狀態：已回機械原點 (就緒)" : "原點狀態：未在機械原點";
        _homeStatusLabel.ForeColor = s.IsAtHome ? Color.LightGreen : Color.Moccasin;

        SetIndicatorColor(_redLampIndicator, s.RedLampOn, Color.Crimson);
        SetIndicatorColor(_yellowLampIndicator, s.YellowLampOn, Color.Gold);
        SetIndicatorColor(_greenLampIndicator, s.GreenLampOn, Color.LimeGreen);

        string rawX10 = x[Station3IoMap.X10_DirectionSensor] ? "ON" : "OFF";
        _liveDirectionValueLabel.Text = $"{FormatDirection(s.LiveDirection)} (X10={rawX10})";
        _latchedDirectionValueLabel.Text = s.LatchedDirection switch
        {
            GrooveDirection.Left => "左側凹槽 (+90°)",
            GrooveDirection.Right => "右側凹槽 (-90°)",
            _ => "待判別"
        };

        _pusherStateLabel.Text = s.IsPusherFront ? "前端點 (X0)" : s.IsPusherBack ? "後端點 / 原點 (X1)" : "移動中";
        _rotaryStateLabel.Text = s.RotaryAngle switch
        {
            RotaryAngleState.Zero => "0° 排料位 (X2)",
            RotaryAngleState.Plus90 => "+90° 端點 (X3)",
            RotaryAngleState.Minus90 => "-90° 端點 (X4)",
            _ => "過渡中"
        };
        _liftStateLabel.Text = s.LiftPosition switch
        {
            LiftPositionState.Top => "上位 / 原點 (X6)",
            LiftPositionState.Bottom => "下位 (X7)",
            _ => "移動中"
        };
        _vacuumStateLabel.Text = s.IsVacuumHolding ? "已吸附工件 (X5=ON)" : "未吸附 (X5=OFF)";

        HighlightStep(s.StepIndex);

        _btnY0Toggle.Text = $"推料缸 Y0 ({(y[Station3IoMap.Y0_PusherExtend] ? "ON" : "OFF")})";
        _btnY3Toggle.Text = $"迴轉 +90° Y3 ({(y[Station3IoMap.Y3_RotaryB1] ? "ON" : "OFF")})";
        _btnY4Toggle.Text = $"迴轉 -90° Y4 ({(y[Station3IoMap.Y4_RotaryB2] ? "ON" : "OFF")})";
        _btnY5Toggle.Text = $"真空吸取 Y5 ({(y[Station3IoMap.Y5_VacuumSuction] ? "ON" : "OFF")})";
        _btnY6Toggle.Text = $"真空放料 Y6 ({(y[Station3IoMap.Y6_VacuumRelease] ? "ON" : "OFF")})";
        _btnY7Toggle.Text = $"升降馬達 Y7 ({(y[Station3IoMap.Y7_LiftMotor] ? "ON" : "OFF")})";

        _totalCountLabel.Text = s.TotalCompletedCount.ToString();
        _leftCountLabel.Text = s.LeftGrooveCount.ToString();
        _rightCountLabel.Text = s.RightGrooveCount.ToString();

        UpdateManualButtonsEnabled(s.CanManualOperate);
        if (s.IsEmergencyStopped)
        {
            _emsLockHintLabel.Text = "急停互鎖中：請先解除 EMS (X17=ON) 後再操作！";
            _emsLockHintLabel.ForeColor = Color.Firebrick;
        }
        else
        {
            _emsLockHintLabel.Text = "EMS 正常 (X17=ON)：可執行手動單動測試。";
            _emsLockHintLabel.ForeColor = Color.ForestGreen;
        }
    }

    private void UpdateManualButtonsEnabled(bool canManualOperate)
    {
        bool manualEnabled = _isConnected && canManualOperate && !_isBusy && !_sequenceRunning;
        _btnY0Toggle.Enabled = manualEnabled;
        _btnY3Toggle.Enabled = manualEnabled;
        _btnY4Toggle.Enabled = manualEnabled;
        _btnRotaryZero.Enabled = manualEnabled;
        _btnY5Toggle.Enabled = manualEnabled;
        _btnY6Toggle.Enabled = manualEnabled;
        _btnY7Toggle.Enabled = manualEnabled;

        bool canStartSequence = _isConnected && canManualOperate && !_isBusy && !_sequenceRunning;
        _btnStartSingle.Enabled = canStartSequence;
        _btnStartContinuous.Enabled = canStartSequence;
        _btnStartHoming.Enabled = canStartSequence;
        _btnStartStepTune.Enabled = canStartSequence || (_isConnected && canManualOperate && _sequenceRunning && _sequenceMode == SequenceRunMode.StepTune && _pausedAtTuneMarker);
        _btnStopSequence.Enabled = _isConnected && _sequenceRunning;
    }

    private void HighlightStep(int activeStepIndex)
    {
        for (int i = 0; i < _stepLabels.Length; i++)
        {
            bool isActive = i == activeStepIndex;
            _stepLabels[i].BackColor = isActive ? Color.FromArgb(212, 244, 220) : Color.White;
            _stepLabels[i].ForeColor = isActive ? Color.DarkGreen : Color.DimGray;
            _stepLabels[i].Font = new Font(Font, isActive ? FontStyle.Bold : FontStyle.Regular);
        }
    }

    private static string FormatDirection(GrooveDirection direction) => direction switch
    {
        GrooveDirection.Left => "左側凹槽",
        GrooveDirection.Right => "右側凹槽",
        _ => "待判別"
    };

    private static void SetIndicatorColor(Panel dot, bool isOn, Color onColor)
    {
        dot.BackColor = isOn ? onColor : Color.FromArgb(70, 74, 82);
    }

    private async Task ToggleYAsync(int pointIndex)
    {
        if (ForceYRequested is null || _isBusy)
        {
            return;
        }

        _isBusy = true;
        UpdateManualButtonsEnabled(canManualOperate: true);
        try
        {
            bool targetOn = !_lastYStates[pointIndex];
            await ForceYRequested.Invoke(pointIndex, targetOn);
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task ExecuteRotaryZeroAsync()
    {
        if (RotaryZeroRequested is null || _isBusy)
        {
            return;
        }

        _isBusy = true;
        UpdateManualButtonsEnabled(canManualOperate: true);
        try
        {
            await RotaryZeroRequested.Invoke();
        }
        finally
        {
            _isBusy = false;
        }
    }
}
