using Fx3uMonitor.Communication;
using Fx3uMonitor.Controls;
using Fx3uMonitor.Station3;

namespace Fx3uMonitor.Forms;

/// <summary>
/// 三菱 PLC FX3U 即時監控與 Y 接點強制輸出主視窗。
/// </summary>
public sealed class MainForm : Form
{
    private const int PollingIntervalMs = 100;
    private const int MaxLogLines = 150;

    private readonly Fx3uSerialClient _plcClient = new();
    private readonly Station3SequenceRunner _sequenceRunner;
    private readonly bool[] _currentXStates = new bool[Fx3uProtocol.PointCount];
    private readonly bool[] _currentYStates = new bool[Fx3uProtocol.PointCount];

    private readonly StatusLamp[] _xLamps = new StatusLamp[Fx3uProtocol.PointCount];
    private readonly StatusLamp[] _yLamps = new StatusLamp[Fx3uProtocol.PointCount];
    private readonly Button[] _yButtons = new Button[Fx3uProtocol.PointCount];

    private ComboBox _portComboBox = null!;
    private Button _refreshPortsButton = null!;
    private Button _connectButton = null!;
    private Label _connectionStatusLabel = null!;
    private Label _lastUpdateLabel = null!;
    private TextBox _logTextBox = null!;
    private Station3Control _station3Control = null!;
    private FlowchartForm? _flowchartForm;
    private DigitalTwinForm? _digitalTwinForm;
    private Station3Snapshot? _latestStation3Snapshot;

    private CancellationTokenSource? _pollingCts;
    private Task? _pollingTask;

    public MainForm()
    {
        _sequenceRunner = new Station3SequenceRunner(
            readX: ct => _plcClient.ReadX0ToX17Async(ct),
            readY: ct => _plcClient.ReadY0ToY17Async(ct),
            forceY: (idx, on, ct) => _plcClient.ForceYAsync(idx, on, ct));
        _sequenceRunner.StatusChanged += OnSequenceStatusChanged;

        InitializeComponent();
        _plcClient.LogMessage += OnPlcLogMessage;
        RefreshAvailablePorts();
        UpdateConnectionUi(connected: false, statusText: "未連線");
    }

    private void InitializeComponent()
    {
        Text = "機丙機台監控 — 三菱 PLC FX3U";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(960, 760);
        Size = new Size(1020, 820);
        Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Regular);
        BackColor = Color.FromArgb(245, 247, 250);

        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(12)
        };
        rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 頂部連線列
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 76f));  // 中央功能分頁區
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 24f));  // 底部通訊紀錄區

        var tabControl = new TabControl
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 8, 0, 0)
        };

        var basicIoTab = new TabPage("基礎 I/O 監控 (X0~X17 / Y0~Y17)")
        {
            BackColor = Color.FromArgb(245, 247, 250),
            Padding = new Padding(8),
            AutoScroll = true
        };
        var basicIoLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2
        };
        basicIoLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        basicIoLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        basicIoLayout.Controls.Add(BuildXMonitorGroup(), 0, 0);
        basicIoLayout.Controls.Add(BuildYControlGroup(), 0, 1);
        basicIoTab.Controls.Add(basicIoLayout);

        _station3Control = new Station3Control();
        _station3Control.ForceYRequested += ForceYFromStation3Async;
        _station3Control.RotaryZeroRequested += RotaryZeroFromStation3Async;
        _station3Control.StartHomingRequested += () => TryStartSequence(() => _sequenceRunner.StartHoming());
        _station3Control.StartSingleCycleRequested += () => TryStartSequence(() => _sequenceRunner.StartSingleCycle());
        _station3Control.StartContinuousCycleRequested += () => TryStartSequence(() => _sequenceRunner.StartContinuousCycle());
        _station3Control.StartOrAdvanceStepTuneRequested += () => TryStartSequence(() => _sequenceRunner.StartOrAdvanceStepTune());
        _station3Control.StopSequenceRequested += async () => await _sequenceRunner.StopAsync();
        _station3Control.InvertDirectionChanged += inv => _sequenceRunner.InvertDirectionSensor = inv;

        var station3Tab = new TabPage("機丙第三題 (方向判別與姿勢調整)")
        {
            BackColor = Color.FromArgb(245, 247, 250)
        };
        station3Tab.Controls.Add(_station3Control);

        tabControl.TabPages.Add(basicIoTab);
        tabControl.TabPages.Add(station3Tab);

        rootLayout.Controls.Add(BuildConnectionPanel(), 0, 0);
        rootLayout.Controls.Add(tabControl, 0, 1);
        rootLayout.Controls.Add(BuildLogGroup(), 0, 2);

        Controls.Add(rootLayout);
    }

    private Control BuildConnectionPanel()
    {
        var panel = new GroupBox
        {
            Text = "序列埠連線設定 (9600, 7, Even, 1)",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(10, 8, 10, 10)
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight
        };

        var portLabel = new Label
        {
            Text = "COM Port：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0)
        };

        _portComboBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 120,
            Margin = new Padding(0, 3, 6, 3)
        };

        _refreshPortsButton = new Button
        {
            Text = "重新整理",
            Width = 86,
            Height = 28,
            Margin = new Padding(0, 2, 12, 2)
        };
        _refreshPortsButton.Click += (_, _) => RefreshAvailablePorts();

        _connectButton = new Button
        {
            Text = "連線",
            Width = 90,
            Height = 28,
            Margin = new Padding(0, 2, 14, 2)
        };
        _connectButton.Click += OnConnectButtonClick;

        _connectionStatusLabel = new Label
        {
            Text = "狀態：未連線",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            ForeColor = Color.DimGray,
            Margin = new Padding(4, 7, 16, 0)
        };

        _lastUpdateLabel = new Label
        {
            Text = "最後更新：--",
            AutoSize = true,
            ForeColor = Color.FromArgb(90, 96, 108),
            Margin = new Padding(0, 7, 16, 0)
        };

        var openFlowchartButton = new Button
        {
            Text = "☀ 動作流程圖視窗",
            Width = 136,
            Height = 28,
            BackColor = Color.FromArgb(14, 165, 233),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font(Font, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 2, 0, 2)
        };
        openFlowchartButton.FlatAppearance.BorderSize = 0;
        openFlowchartButton.Click += (_, _) => OpenOrFocusFlowchartWindow();

        var openDigitalTwinButton = new Button
        {
            Text = "🧊 3D 數位孿生",
            Width = 122,
            Height = 28,
            BackColor = Color.FromArgb(2, 132, 199),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font(Font, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(8, 2, 0, 2)
        };
        openDigitalTwinButton.FlatAppearance.BorderSize = 0;
        openDigitalTwinButton.Click += (_, _) => OpenOrFocusDigitalTwinWindow();

        flow.Controls.AddRange(new Control[]
        {
            portLabel,
            _portComboBox,
            _refreshPortsButton,
            _connectButton,
            _connectionStatusLabel,
            _lastUpdateLabel,
            openFlowchartButton,
            openDigitalTwinButton
        });

        panel.Controls.Add(flow);
        return panel;
    }

    private Control BuildXMonitorGroup()
    {
        var group = new GroupBox
        {
            Text = "X 輸入接點監控 (X0~X7, X10~X17 — ON 亮綠燈 / OFF 熄滅)",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(10, 8, 10, 10),
            Margin = new Padding(0, 8, 0, 0)
        };

        var grid = CreateIoGridLayout(rows: 2, columns: 8);
        for (int i = 0; i < Fx3uProtocol.PointCount; i++)
        {
            int row = i / 8;
            int col = i % 8;
            string name = Fx3uProtocol.FormatPointName("X", i);

            var cell = new Panel
            {
                Dock = DockStyle.Fill,
                Height = 62,
                Margin = new Padding(4),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var label = new Label
            {
                Text = name,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(Font, FontStyle.Bold)
            };

            var lamp = new StatusLamp
            {
                Size = new Size(28, 28),
                Location = new Point(35, 26)
            };
            lamp.Anchor = AnchorStyles.Top;
            cell.Resize += (_, _) => lamp.Left = (cell.ClientSize.Width - lamp.Width) / 2;

            cell.Controls.Add(lamp);
            cell.Controls.Add(label);
            _xLamps[i] = lamp;

            grid.Controls.Add(cell, col, row);
        }

        group.Controls.Add(grid);
        return group;
    }

    private Control BuildYControlGroup()
    {
        var group = new GroupBox
        {
            Text = "Y 輸出接點監控與強制控制 (Y0~Y7, Y10~Y17 — 依目前讀取狀態切換 ON/OFF)",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(10, 8, 10, 10),
            Margin = new Padding(0, 8, 0, 0)
        };

        var grid = CreateIoGridLayout(rows: 2, columns: 8);
        for (int i = 0; i < Fx3uProtocol.PointCount; i++)
        {
            int pointIndex = i;
            int row = i / 8;
            int col = i % 8;
            string name = Fx3uProtocol.FormatPointName("Y", pointIndex);

            var cell = new Panel
            {
                Dock = DockStyle.Fill,
                Height = 92,
                Margin = new Padding(4),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(4)
            };

            var lamp = new StatusLamp
            {
                Size = new Size(26, 26),
                Top = 6
            };
            cell.Resize += (_, _) => lamp.Left = (cell.ClientSize.Width - lamp.Width) / 2;

            var button = new Button
            {
                Text = $"{name} (OFF)",
                Dock = DockStyle.Bottom,
                Height = 46,
                Enabled = false,
                UseVisualStyleBackColor = true,
                Font = new Font(Font.FontFamily, 8.75f, FontStyle.Bold)
            };
            button.Click += async (_, _) => await OnYButtonClickAsync(pointIndex);

            cell.Controls.Add(lamp);
            cell.Controls.Add(button);

            _yLamps[pointIndex] = lamp;
            _yButtons[pointIndex] = button;

            grid.Controls.Add(cell, col, row);
        }

        group.Controls.Add(grid);
        return group;
    }

    private Control BuildLogGroup()
    {
        var group = new GroupBox
        {
            Text = "通訊紀錄 (Raw Hex TX/RX)",
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 8, 10, 10),
            Margin = new Padding(0, 8, 0, 0)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var clearButton = new Button
        {
            Text = "清除紀錄",
            Width = 86,
            Height = 26,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, 0, 0, 6)
        };
        clearButton.Click += (_, _) => _logTextBox.Clear();

        _logTextBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 9f),
            BackColor = Color.FromArgb(24, 26, 30),
            ForeColor = Color.FromArgb(215, 222, 230)
        };

        layout.Controls.Add(clearButton, 0, 0);
        layout.Controls.Add(_logTextBox, 0, 1);
        group.Controls.Add(layout);
        return group;
    }

    private static TableLayoutPanel CreateIoGridLayout(int rows, int columns)
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = columns,
            RowCount = rows
        };

        for (int c = 0; c < columns; c++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        }

        for (int r = 0; r < rows; r++)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        return grid;
    }

    private void RefreshAvailablePorts()
    {
        string? previous = _portComboBox.SelectedItem as string;
        string[] ports = Fx3uSerialClient.GetAvailablePorts();

        _portComboBox.Items.Clear();
        _portComboBox.Items.AddRange(ports);

        if (ports.Length == 0)
        {
            return;
        }

        int index = previous is not null ? Array.IndexOf(ports, previous) : -1;
        _portComboBox.SelectedIndex = index >= 0 ? index : 0;
    }

    private async void OnConnectButtonClick(object? sender, EventArgs e)
    {
        if (_plcClient.IsConnected)
        {
            await DisconnectAsync("已中斷連線");
            return;
        }

        if (_portComboBox.SelectedItem is not string portName || string.IsNullOrWhiteSpace(portName))
        {
            MessageBox.Show(this, "請先選擇可用的 COM Port。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            _plcClient.Connect(portName);
            UpdateConnectionUi(connected: true, statusText: $"已連線 ({portName})");
            StartPolling();
        }
        catch (Exception ex)
        {
            AppendLog($"連線失敗：{ex.Message}");
            MessageBox.Show(this, $"無法開啟 {portName}：{ex.Message}", "連線失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
            await DisconnectAsync("未連線");
        }
    }

    private void StartPolling()
    {
        StopPollingCore();
        _pollingCts = new CancellationTokenSource();
        _pollingTask = PollPlcLoopAsync(_pollingCts.Token);
    }

    private async Task PollPlcLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(PollingIntervalMs));

        try
        {
            await PollOnceAsync(cancellationToken);

            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await PollOnceAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // 正常停止輪詢
        }
    }

    private async Task PollOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            bool[] xStates = await _plcClient.ReadX0ToX17Async(cancellationToken);
            bool[] yStates = await _plcClient.ReadY0ToY17Async(cancellationToken);

            if (IsDisposed || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            ApplyXStates(xStates);
            ApplyYStates(yStates);
            _latestStation3Snapshot = _station3Control.UpdateFromPlc(xStates, yStates, _sequenceRunner.CurrentMode);
            _flowchartForm?.UpdateSnapshot(_latestStation3Snapshot);
            _digitalTwinForm?.UpdatePlcState(true, xStates, yStates, _latestStation3Snapshot);
            _connectionStatusLabel.Text = $"狀態：已連線 ({_portComboBox.SelectedItem})";
            _connectionStatusLabel.ForeColor = Color.ForestGreen;
            _lastUpdateLabel.Text = $"最後更新：{DateTime.Now:HH:mm:ss.fff}";
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (IsDisposed || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            _connectionStatusLabel.Text = "狀態：通訊逾時/異常";
            _connectionStatusLabel.ForeColor = Color.Firebrick;
            AppendLog($"輪詢錯誤：{ex.Message}");
        }
    }

    private async Task OnYButtonClickAsync(int pointIndex)
    {
        if (!_plcClient.IsConnected)
        {
            return;
        }

        Button clickedButton = _yButtons[pointIndex];
        clickedButton.Enabled = false;

        try
        {
            // 依畫面上目前記錄到的 PLC Y 狀態決定發送 ON 或 OFF
            bool currentOn = _currentYStates[pointIndex];
            bool targetOn = !currentOn;

            await _plcClient.ForceYAsync(pointIndex, targetOn);

            // 寫入成功後立即重讀 Y 狀態以同步燈號與畫面紀錄
            bool[] latestYStates = await _plcClient.ReadY0ToY17Async();
            ApplyYStates(latestYStates);
            _lastUpdateLabel.Text = $"最後更新：{DateTime.Now:HH:mm:ss.fff}";
        }
        catch (Exception ex)
        {
            string pointName = Fx3uProtocol.FormatPointName("Y", pointIndex);
            AppendLog($"強制輸出 {pointName} 失敗：{ex.Message}");
            MessageBox.Show(this, $"強制輸出 {pointName} 失敗：{ex.Message}", "通訊錯誤", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!IsDisposed)
            {
                clickedButton.Enabled = _plcClient.IsConnected;
            }
        }
    }

    private void ApplyXStates(bool[] xStates)
    {
        for (int i = 0; i < Fx3uProtocol.PointCount; i++)
        {
            _currentXStates[i] = xStates[i];
            _xLamps[i].IsOn = xStates[i];
        }
    }

    private void ApplyYStates(bool[] yStates)
    {
        for (int i = 0; i < Fx3uProtocol.PointCount; i++)
        {
            bool isOn = yStates[i];
            _currentYStates[i] = isOn;
            _yLamps[i].IsOn = isOn;

            string name = Fx3uProtocol.FormatPointName("Y", i);
            _yButtons[i].Text = isOn ? $"{name} (ON)" : $"{name} (OFF)";
            _yButtons[i].BackColor = isOn ? Color.FromArgb(220, 248, 224) : SystemColors.Control;
        }
    }

    private void ResetAllIoIndicators()
    {
        for (int i = 0; i < Fx3uProtocol.PointCount; i++)
        {
            _xLamps[i].IsOn = false;
            _yLamps[i].IsOn = false;
            _currentYStates[i] = false;

            string name = Fx3uProtocol.FormatPointName("Y", i);
            _yButtons[i].Text = $"{name} (OFF)";
            _yButtons[i].BackColor = SystemColors.Control;
        }
    }

    private void UpdateConnectionUi(bool connected, string statusText)
    {
        _portComboBox.Enabled = !connected;
        _refreshPortsButton.Enabled = !connected;
        _connectButton.Text = connected ? "斷線" : "連線";
        _connectionStatusLabel.Text = $"狀態：{statusText}";
        _connectionStatusLabel.ForeColor = connected ? Color.ForestGreen : Color.DimGray;

        foreach (Button button in _yButtons)
        {
            button.Enabled = connected;
        }

        _station3Control.SetConnectionState(connected);
    }

    private async Task ForceYFromStation3Async(int pointIndex, bool turnOn)
    {
        if (!_plcClient.IsConnected)
        {
            return;
        }

        try
        {
            await _plcClient.ForceYAsync(pointIndex, turnOn);
            await RefreshBothTabsAfterWriteAsync();
        }
        catch (Exception ex)
        {
            string pointName = Fx3uProtocol.FormatPointName("Y", pointIndex);
            AppendLog($"第三題手動控制 {pointName} 失敗：{ex.Message}");
            MessageBox.Show(this, $"強制輸出 {pointName} 失敗：{ex.Message}", "通訊錯誤", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task RotaryZeroFromStation3Async()
    {
        if (!_plcClient.IsConnected)
        {
            return;
        }

        try
        {
            // 依據規格：迴轉缸轉至 0° 排料位置需同時啟動 Y3 與 Y4
            await _plcClient.ForceYAsync(Station3IoMap.Y3_RotaryB1, true);
            await _plcClient.ForceYAsync(Station3IoMap.Y4_RotaryB2, true);
            await RefreshBothTabsAfterWriteAsync();
        }
        catch (Exception ex)
        {
            AppendLog($"第三題迴轉至 0° (Y3+Y4) 失敗：{ex.Message}");
            MessageBox.Show(this, $"迴轉至 0° 失敗：{ex.Message}", "通訊錯誤", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task RefreshBothTabsAfterWriteAsync()
    {
        bool[] latestX = await _plcClient.ReadX0ToX17Async();
        bool[] latestY = await _plcClient.ReadY0ToY17Async();
        if (IsDisposed)
        {
            return;
        }

        ApplyXStates(latestX);
        ApplyYStates(latestY);
        _latestStation3Snapshot = _station3Control.UpdateFromPlc(latestX, latestY, _sequenceRunner.CurrentMode);
        _flowchartForm?.UpdateSnapshot(_latestStation3Snapshot);
        _digitalTwinForm?.UpdatePlcState(true, latestX, latestY, _latestStation3Snapshot);
        _lastUpdateLabel.Text = $"最後更新：{DateTime.Now:HH:mm:ss.fff}";
    }

    private void OpenOrFocusDigitalTwinWindow()
    {
        if (_digitalTwinForm is { IsDisposed: false })
        {
            _digitalTwinForm.BringToFront();
            _digitalTwinForm.Activate();
            return;
        }

        _digitalTwinForm = new DigitalTwinForm(_plcClient.IsConnected);
        _digitalTwinForm.FormClosed += (_, _) => _digitalTwinForm = null;
        if (_plcClient.IsConnected)
        {
            _digitalTwinForm.UpdatePlcState(true, _currentXStates, _currentYStates, _latestStation3Snapshot);
        }
        _digitalTwinForm.Show(this);
    }

    private void OpenOrFocusFlowchartWindow()
    {
        if (_flowchartForm is { IsDisposed: false })
        {
            _flowchartForm.BringToFront();
            _flowchartForm.Activate();
            return;
        }

        _flowchartForm = new FlowchartForm();
        _flowchartForm.FormClosed += (_, _) => _flowchartForm = null;
        if (_plcClient.IsConnected && _latestStation3Snapshot is not null)
        {
            _flowchartForm.UpdateSnapshot(_latestStation3Snapshot);
        }
        else
        {
            _flowchartForm.SetDisconnected();
        }
        _flowchartForm.Show(this);
    }

    private void TryStartSequence(Action startAction)
    {
        if (!_plcClient.IsConnected)
        {
            return;
        }

        try
        {
            startAction();
        }
        catch (Exception ex)
        {
            AppendLog($"動作啟動失敗：{ex.Message}");
            MessageBox.Show(this, ex.Message, "無法啟動", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OnSequenceStatusChanged(string statusText)
    {
        if (IsDisposed)
        {
            return;
        }

        void UpdateUi()
        {
            _station3Control.SetSequenceRunnerState(
                _sequenceRunner.IsRunning,
                _sequenceRunner.CurrentMode,
                _sequenceRunner.IsPausedAtTuneMarker,
                statusText);
            AppendLog($"[動作序列] {statusText}");
        }

        if (InvokeRequired)
        {
            BeginInvoke(UpdateUi);
        }
        else
        {
            UpdateUi();
        }
    }

    private async Task DisconnectAsync(string statusText)
    {
        await _sequenceRunner.StopAsync();
        await StopPollingAsync();
        _plcClient.Disconnect();
        _latestStation3Snapshot = null;
        _flowchartForm?.SetDisconnected();
        _digitalTwinForm?.SetDisconnected();
        ResetAllIoIndicators();
        UpdateConnectionUi(connected: false, statusText: statusText);
    }

    private void StopPollingCore()
    {
        _pollingCts?.Cancel();
        _pollingCts?.Dispose();
        _pollingCts = null;
    }

    private async Task StopPollingAsync()
    {
        if (_pollingCts is not null)
        {
            _pollingCts.Cancel();
            if (_pollingTask is not null)
            {
                try
                {
                    await _pollingTask;
                }
                catch (OperationCanceledException)
                {
                    // 預期取消
                }
            }
            _pollingCts.Dispose();
            _pollingCts = null;
            _pollingTask = null;
        }
    }

    private void OnPlcLogMessage(string message)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(() => AppendLog(message));
        }
        else
        {
            AppendLog(message);
        }
    }

    private void AppendLog(string message)
    {
        if (_logTextBox.IsDisposed)
        {
            return;
        }

        if (_logTextBox.Lines.Length >= MaxLogLines)
        {
            _logTextBox.Clear();
        }

        _logTextBox.AppendText($"[{DateTime.Now:HH:mm:ss.fff}] {message}{Environment.NewLine}");
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        StopPollingCore();
        _sequenceRunner.StatusChanged -= OnSequenceStatusChanged;
        _sequenceRunner.Dispose();
        _flowchartForm?.Close();
        _digitalTwinForm?.Close();
        _plcClient.LogMessage -= OnPlcLogMessage;
        _plcClient.Dispose();
        base.OnFormClosing(e);
    }
}
