using Fx3uMonitor.Controls;
using Fx3uMonitor.Station3;

namespace Fx3uMonitor.Forms;

/// <summary>
/// 機電整合丙級第三題「動作流程圖」獨立視窗（夏天藍天白雲色系）。
/// 包含賦歸、單一、連續、指定四大模式，支援條列全部步驟與即時高亮顯示目前執行步驟。
/// </summary>
public sealed class FlowchartForm : Form
{
    private readonly Dictionary<FlowchartModeTab, Button> _modeButtons = new();
    private FlowchartModeTab _selectedTab = FlowchartModeTab.Single;
    private Station3Snapshot? _latestSnapshot;

    private CheckBox _autoFollowCheckBox = null!;
    private Label _liveModeLabel = null!;
    private Label _liveStepLabel = null!;
    private Label _continuousProgressLabel = null!;
    private FlowchartCanvas _flowchartCanvas = null!;
    private ListView _stepListView = null!;

    public FlowchartForm()
    {
        InitializeComponent();
        SelectModeTab(FlowchartModeTab.Single, userTriggered: false);
    }

    public void UpdateSnapshot(Station3Snapshot snapshot)
    {
        _latestSnapshot = snapshot;

        if (_autoFollowCheckBox.Checked && _selectedTab != snapshot.ActiveFlowchartMode)
        {
            _selectedTab = snapshot.ActiveFlowchartMode;
            UpdateModeButtonStyles();
            RebuildStepList();
        }

        RefreshVisualState();
    }

    public void SetDisconnected()
    {
        _latestSnapshot = null;
        _liveModeLabel.Text = "PLC 狀態：未連線";
        _liveStepLabel.Text = "目前步驟：--";
        _continuousProgressLabel.Text = "連續計數：0 / 4 件";
        RefreshVisualState();
    }

    private void InitializeComponent()
    {
        Text = "機丙第三題 — 動作流程圖 (賦歸 / 單一 / 連續 / 指定)";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(1060, 740);
        Size = new Size(1160, 840);
        Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Regular);
        BackColor = Color.FromArgb(240, 249, 255);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        root.Controls.Add(BuildSkyHeader(), 0, 0);
        root.Controls.Add(BuildLiveStatusStrip(), 0, 1);
        root.Controls.Add(BuildBodySplit(), 0, 2);

        Controls.Add(root);
    }

    private Control BuildSkyHeader()
    {
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 64,
            BackColor = Color.FromArgb(14, 165, 233),
            Padding = new Padding(14, 10, 14, 10)
        };

        var title = new Label
        {
            Text = "☀ 機丙第三題 動作流程圖監看",
            ForeColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 12f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(14, 18)
        };

        var buttonFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 4, 0, 0)
        };

        AddModeButton(buttonFlow, FlowchartModeTab.Homing, "1. 賦歸模式");
        AddModeButton(buttonFlow, FlowchartModeTab.Single, "2. 單一循環");
        AddModeButton(buttonFlow, FlowchartModeTab.Continuous, "3. 連續循環");
        AddModeButton(buttonFlow, FlowchartModeTab.StepTune, "4. 指定功能 (#)");

        _autoFollowCheckBox = new CheckBox
        {
            Text = "自動跟隨 PLC",
            Checked = true,
            AutoSize = true,
            ForeColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9.25f, FontStyle.Bold),
            Margin = new Padding(14, 9, 4, 0)
        };
        _autoFollowCheckBox.CheckedChanged += (_, _) =>
        {
            if (_autoFollowCheckBox.Checked && _latestSnapshot is not null)
            {
                SelectModeTab(_latestSnapshot.ActiveFlowchartMode, userTriggered: false);
            }
        };
        buttonFlow.Controls.Add(_autoFollowCheckBox);

        header.Controls.Add(title);
        header.Controls.Add(buttonFlow);
        return header;
    }

    private void AddModeButton(FlowLayoutPanel container, FlowchartModeTab mode, string text)
    {
        var button = new Button
        {
            Text = text,
            Width = 128,
            Height = 36,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 0, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9.25f, FontStyle.Bold)
        };
        button.FlatAppearance.BorderSize = 1;
        button.Click += (_, _) => SelectModeTab(mode, userTriggered: true);
        _modeButtons[mode] = button;
        container.Controls.Add(button);
    }

    private Control BuildLiveStatusStrip()
    {
        var strip = new Panel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = Color.FromArgb(224, 242, 254),
            Padding = new Padding(14, 8, 14, 8)
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight
        };

        _liveModeLabel = new Label
        {
            Text = "PLC 狀態：未連線",
            AutoSize = true,
            ForeColor = Color.FromArgb(3, 105, 161),
            Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold),
            Margin = new Padding(0, 3, 24, 0)
        };

        _liveStepLabel = new Label
        {
            Text = "目前步驟：--",
            AutoSize = true,
            ForeColor = Color.FromArgb(15, 23, 42),
            Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold),
            Margin = new Padding(0, 3, 24, 0)
        };

        _continuousProgressLabel = new Label
        {
            Text = "連續計數：0 / 4 件",
            AutoSize = true,
            ForeColor = Color.FromArgb(2, 132, 199),
            Font = new Font("Microsoft JhengHei UI", 9.25f, FontStyle.Bold),
            Margin = new Padding(0, 3, 24, 0)
        };

        var legend = new Label
        {
            Text = "圖例：橘色 [#] = 指定功能(調機)暫停點",
            AutoSize = true,
            ForeColor = Color.FromArgb(194, 65, 12),
            Font = new Font("Microsoft JhengHei UI", 8.75f, FontStyle.Bold),
            Margin = new Padding(0, 4, 0, 0)
        };

        flow.Controls.AddRange(new Control[]
        {
            _liveModeLabel,
            _liveStepLabel,
            _continuousProgressLabel,
            legend
        });

        strip.Controls.Add(flow);
        return strip;
    }

    private Control BuildBodySplit()
    {
        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(10)
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68f));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));

        var canvasFrame = new GroupBox
        {
            Text = "題庫對應動作流程圖 (藍天白雲即時追蹤)",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(3, 105, 161),
            Padding = new Padding(6)
        };
        _flowchartCanvas = new FlowchartCanvas { Dock = DockStyle.Fill };
        canvasFrame.Controls.Add(_flowchartCanvas);

        var listFrame = new GroupBox
        {
            Text = "全部步驟條列明細",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(3, 105, 161),
            Padding = new Padding(8),
            Margin = new Padding(8, 0, 0, 0)
        };

        _stepListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            BackColor = Color.White
        };
        _stepListView.Columns.Add("狀態", 54);
        _stepListView.Columns.Add("步驟", 130);
        _stepListView.Columns.Add("條件 / 動作說明", 220);

        listFrame.Controls.Add(_stepListView);

        split.Controls.Add(canvasFrame, 0, 0);
        split.Controls.Add(listFrame, 1, 0);
        return split;
    }

    private void SelectModeTab(FlowchartModeTab mode, bool userTriggered)
    {
        if (userTriggered && _latestSnapshot is not null && mode != _latestSnapshot.ActiveFlowchartMode)
        {
            _autoFollowCheckBox.Checked = false;
        }

        _selectedTab = mode;
        UpdateModeButtonStyles();
        RebuildStepList();
        RefreshVisualState();
    }

    private void UpdateModeButtonStyles()
    {
        foreach ((FlowchartModeTab mode, Button btn) in _modeButtons)
        {
            bool selected = mode == _selectedTab;
            bool isLive = _latestSnapshot is not null && _latestSnapshot.ActiveFlowchartMode == mode;

            btn.BackColor = selected ? Color.White : Color.FromArgb(56, 189, 248);
            btn.ForeColor = selected ? Color.FromArgb(3, 105, 161) : Color.White;
            btn.FlatAppearance.BorderColor = isLive ? Color.Gold : Color.FromArgb(186, 230, 253);
            btn.FlatAppearance.BorderSize = isLive ? 2 : 1;
        }
    }

    private void RebuildStepList()
    {
        _stepListView.Items.Clear();
        IReadOnlyList<FlowchartStepDefinition> steps = Station3FlowchartCatalog.GetSteps(_selectedTab);

        foreach (FlowchartStepDefinition step in steps)
        {
            string title = step.HasTunePauseMarker ? $"{step.Title} [#]" : step.Title;
            var item = new ListViewItem(string.Empty) { Tag = step.Id };
            item.SubItems.Add(title);
            item.SubItems.Add(step.Subtitle);
            _stepListView.Items.Add(item);
        }
    }

    private void RefreshVisualState()
    {
        if (_latestSnapshot is null)
        {
            _flowchartCanvas.UpdateState(_selectedTab, activeStepId: null, isActiveMode: false, isEmergencyStopped: false);
            HighlightStepList(activeStepId: null, isActiveMode: false, isEms: false);
            return;
        }

        Station3Snapshot s = _latestSnapshot;
        bool isActiveMode = _selectedTab == s.ActiveFlowchartMode;

        _liveModeLabel.Text = $"PLC 狀態：{s.ModeDisplayText}";
        _liveModeLabel.ForeColor = s.IsEmergencyStopped ? Color.Firebrick : Color.FromArgb(3, 105, 161);

        IReadOnlyList<FlowchartStepDefinition> activeSteps = Station3FlowchartCatalog.GetSteps(s.ActiveFlowchartMode);
        FlowchartStepDefinition? currentDef = activeSteps.FirstOrDefault(st => st.Id == s.ActiveFlowchartStepId);
        string angleTag = s.RotaryAngle switch
        {
            RotaryAngleState.Plus90 => "+90°",
            RotaryAngleState.Minus90 => "-90°",
            RotaryAngleState.Zero => "0°",
            _ => s.LatchedDirection switch
            {
                GrooveDirection.Left => "目標 +90°",
                GrooveDirection.Right => "目標 -90°",
                _ => "--"
            }
        };
        _liveStepLabel.Text = currentDef is not null
            ? $"目前步驟：▶ [{currentDef.Id}] {currentDef.Title}（迴轉：{angleTag}）"
            : $"目前步驟：{s.ActiveFlowchartStepId}（迴轉：{angleTag}）";
        _liveStepLabel.ForeColor = s.IsEmergencyStopped ? Color.Firebrick : Color.FromArgb(15, 23, 42);

        _continuousProgressLabel.Text = $"連續計數：{s.ContinuousCycleProgress} / 4 件";

        UpdateModeButtonStyles();
        _flowchartCanvas.UpdateState(_selectedTab, s.ActiveFlowchartStepId, isActiveMode, s.IsEmergencyStopped);
        HighlightStepList(s.ActiveFlowchartStepId, isActiveMode, s.IsEmergencyStopped);
    }

    private void HighlightStepList(string? activeStepId, bool isActiveMode, bool isEms)
    {
        foreach (ListViewItem item in _stepListView.Items)
        {
            bool isActive = isActiveMode && item.Tag is string id && id == activeStepId;
            item.Text = isActive ? (isEms ? "■ 急停" : "▶ 執行") : string.Empty;
            item.BackColor = isActive
                ? (isEms ? Color.FromArgb(254, 226, 226) : Color.FromArgb(255, 248, 214))
                : Color.White;
            item.ForeColor = isActive
                ? (isEms ? Color.Firebrick : Color.FromArgb(3, 105, 161))
                : Color.FromArgb(30, 41, 59);
            item.Font = new Font(_stepListView.Font, isActive ? FontStyle.Bold : FontStyle.Regular);
        }
    }
}
