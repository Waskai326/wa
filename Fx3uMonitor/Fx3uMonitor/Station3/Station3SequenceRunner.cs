namespace Fx3uMonitor.Station3;

public enum SequenceRunMode
{
    None,
    Homing,
    SingleCycle,
    ContinuousCycle,
    StepTune
}

/// <summary>
/// 機丙第三題上位機自動動作執行器：支援一鍵啟動「賦歸、單一循環、連續循環 (4件)、指定功能 (# 單步)」與急停互鎖。
/// </summary>
public sealed class Station3SequenceRunner : IDisposable
{
    private readonly Func<CancellationToken, Task<bool[]>> _readX;
    private readonly Func<CancellationToken, Task<bool[]>> _readY;
    private readonly Func<int, bool, CancellationToken, Task> _forceY;
    private readonly int _pollDelayMs;
    private readonly int _stepTimeoutMs;
    private readonly int _directionSettleDelayMs;
    private readonly int _vacuumSettleDelayMs;

    private CancellationTokenSource? _cts;
    private Task? _runningTask;
    private TaskCompletionSource<bool>? _stepAdvanceTcs;

    public bool IsRunning => _runningTask is { IsCompleted: false };
    public SequenceRunMode CurrentMode { get; private set; } = SequenceRunMode.None;
    public bool IsPausedAtTuneMarker { get; private set; }
    public bool InvertDirectionSensor { get; set; }

    public event Action<string>? StatusChanged;

    public Station3SequenceRunner(
        Func<CancellationToken, Task<bool[]>> readX,
        Func<CancellationToken, Task<bool[]>> readY,
        Func<int, bool, CancellationToken, Task> forceY,
        int pollDelayMs = 50,
        int stepTimeoutMs = 6000,
        int directionSettleDelayMs = 250,
        int vacuumSettleDelayMs = 400)
    {
        _readX = readX;
        _readY = readY;
        _forceY = forceY;
        _pollDelayMs = pollDelayMs;
        _stepTimeoutMs = stepTimeoutMs;
        _directionSettleDelayMs = directionSettleDelayMs;
        _vacuumSettleDelayMs = vacuumSettleDelayMs;
    }

    public void StartHoming() => StartSequence(SequenceRunMode.Homing, RunHomingAsync);

    public void StartSingleCycle() => StartSequence(SequenceRunMode.SingleCycle, ct => RunSingleCycleAsync(isStepTune: false, ct));

    public void StartContinuousCycle() => StartSequence(SequenceRunMode.ContinuousCycle, RunContinuousCycleAsync);

    public void StartOrAdvanceStepTune()
    {
        if (IsRunning && CurrentMode == SequenceRunMode.StepTune && IsPausedAtTuneMarker)
        {
            IsPausedAtTuneMarker = false;
            _stepAdvanceTcs?.TrySetResult(true);
            return;
        }

        StartSequence(SequenceRunMode.StepTune, ct => RunSingleCycleAsync(isStepTune: true, ct));
    }

    public async Task StopAsync()
    {
        if (_cts is null)
        {
            return;
        }

        _cts.Cancel();
        _stepAdvanceTcs?.TrySetCanceled();

        if (_runningTask is not null)
        {
            try
            {
                await _runningTask;
            }
            catch (OperationCanceledException)
            {
                // 正常停止
            }
            catch
            {
                // 停止期間忽略背景例外
            }
        }

        CurrentMode = SequenceRunMode.None;
        IsPausedAtTuneMarker = false;
        EmitStatus("已停止動作序列。");
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }

    private void StartSequence(SequenceRunMode mode, Func<CancellationToken, Task> runner)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("目前已有動作序列正在執行中，請先停止。");
        }

        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        CurrentMode = mode;
        IsPausedAtTuneMarker = false;

        CancellationToken token = _cts.Token;
        _runningTask = Task.Run(async () =>
        {
            try
            {
                await runner(token);
            }
            catch (OperationCanceledException)
            {
                EmitStatus("動作已取消停止。");
            }
            catch (Exception ex)
            {
                EmitStatus($"動作中止：{ex.Message}");
            }
            finally
            {
                CurrentMode = SequenceRunMode.None;
                IsPausedAtTuneMarker = false;
            }
        }, token);
    }

    private async Task RunHomingAsync(CancellationToken ct)
    {
        EmitStatus("原點復歸：啟動復歸燈 (YL) 並確認真空釋放...");
        await EnsureSafeAndNotEmsAsync(ct);

        await _forceY(Station3IoMap.Y17_GreenLamp, false, ct);
        await _forceY(Station3IoMap.Y15_RedLamp, false, ct);
        await _forceY(Station3IoMap.Y16_YellowLamp, true, ct);

        await _forceY(Station3IoMap.Y5_VacuumSuction, false, ct);
        await _forceY(Station3IoMap.Y6_VacuumRelease, true, ct);
        await Task.Delay(250, ct);
        await _forceY(Station3IoMap.Y6_VacuumRelease, false, ct);

        EmitStatus("原點復歸：升降模組回上位 (d0 X6)...");
        bool[] x = await ReadXCheckedAsync(ct);
        if (!x[Station3IoMap.X6_LiftTop])
        {
            await _forceY(Station3IoMap.Y7_LiftMotor, true, ct);
            await WaitUntilAsync(xArr => xArr[Station3IoMap.X6_LiftTop], "升降上端點 X6", ct);
            await _forceY(Station3IoMap.Y7_LiftMotor, false, ct);
        }

        EmitStatus("原點復歸：推料缸退回後端 (a0 X1) 與迴轉歸位...");
        await _forceY(Station3IoMap.Y0_PusherExtend, false, ct);
        await WaitUntilAsync(xArr => xArr[Station3IoMap.X1_PusherBack], "推料後端點 X1", ct);

        await _forceY(Station3IoMap.Y3_RotaryB1, true, ct);
        await _forceY(Station3IoMap.Y4_RotaryB2, true, ct);
        await WaitUntilAsync(xArr => xArr[Station3IoMap.X2_RotaryZero], "迴轉 0° X2", ct);
        await _forceY(Station3IoMap.Y3_RotaryB1, false, ct);
        await _forceY(Station3IoMap.Y4_RotaryB2, false, ct);

        await _forceY(Station3IoMap.Y16_YellowLamp, false, ct);
        await _forceY(Station3IoMap.Y17_GreenLamp, true, ct);
        EmitStatus("原點復歸完成，已回到機械原點待機。");
    }

    private async Task RunContinuousCycleAsync(CancellationToken ct)
    {
        for (int cycle = 1; cycle <= 4; cycle++)
        {
            EmitStatus($"連續循環：開始第 {cycle} / 4 個工件...");
            await RunSingleCycleAsync(isStepTune: false, ct);
        }

        EmitStatus("連續循環完成（已完成 4 個工件），回到待機狀態。");
    }

    private async Task RunSingleCycleAsync(bool isStepTune, CancellationToken ct)
    {
        await EnsureSafeAndNotEmsAsync(ct);

        await _forceY(Station3IoMap.Y17_GreenLamp, false, ct);
        await _forceY(Station3IoMap.Y15_RedLamp, true, ct);
        await _forceY(Station3IoMap.Y3_RotaryB1, false, ct);
        await _forceY(Station3IoMap.Y4_RotaryB2, false, ct);

        if (isStepTune)
        {
            await WaitForStepTuneContinueAsync("調機 #1：已啟動，請按「下一步 (#)」執行推料定位", ct);
        }

        // 1. 推料缸推出定位 (X0)，全程高頻取樣 X10 亮起次數（邊緣上升次數）
        //    實機規格：X10 亮兩次以上 (ON->OFF->ON) = 右側 (-90°)；持續亮著 (僅亮一次) = 左側 (+90°)
        EmitStatus("步驟 1：推料缸推出至前端點 (X0) 並偵測 X10 脈衝次數...");
        bool[] xInitial = await ReadXCheckedAsync(ct);
        bool prevX10 = xInitial[Station3IoMap.X10_DirectionSensor];
        int x10RisingEdges = prevX10 ? 1 : 0;
        bool sawX10DropAfterOn = false;

        void SampleX10(bool currentX10)
        {
            if (!prevX10 && currentX10)
            {
                x10RisingEdges++;
            }
            if (x10RisingEdges >= 1 && !currentX10)
            {
                sawX10DropAfterOn = true;
            }
            prevX10 = currentX10;
        }

        await _forceY(Station3IoMap.Y0_PusherExtend, true, ct);

        DateTime frontDeadline = DateTime.UtcNow.AddMilliseconds(_stepTimeoutMs);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            bool[] xSample = await ReadXCheckedAsync(ct);
            SampleX10(xSample[Station3IoMap.X10_DirectionSensor]);
            if (xSample[Station3IoMap.X0_PusherFront])
            {
                break;
            }
            if (DateTime.UtcNow >= frontDeadline)
            {
                throw new TimeoutException($"等待「推料前端點 X0」逾時（超過 {_stepTimeoutMs} ms）。");
            }
        }

        // 到達 X0 後於穩定期間繼續取樣 X10，確保不漏掉最後一段上升緣
        DateTime settleEnd = DateTime.UtcNow.AddMilliseconds(_directionSettleDelayMs);
        bool[] xAtFront = await ReadXCheckedAsync(ct);
        SampleX10(xAtFront[Station3IoMap.X10_DirectionSensor]);
        while (DateTime.UtcNow < settleEnd)
        {
            ct.ThrowIfCancellationRequested();
            xAtFront = await ReadXCheckedAsync(ct);
            SampleX10(xAtFront[Station3IoMap.X10_DirectionSensor]);
        }

        // 2. 依 X10 亮起次數判別方向：亮 2 次以上 = 右側 (-90°)；持續亮著 (1 次) = 左側 (+90°)
        bool isRightByPulse = x10RisingEdges >= 2;
        bool isLeft = InvertDirectionSensor ? isRightByPulse : !isRightByPulse;
        EmitStatus(
            $"步驟 2：s1 (X10 亮起次數={x10RisingEdges}, 曾熄滅={sawX10DropAfterOn}, 末態={(xAtFront[Station3IoMap.X10_DirectionSensor] ? "ON" : "OFF")}) → 判別為{(isLeft ? "左側 (+90°)" : "右側 (-90°)")}凹槽");

        if (isStepTune)
        {
            await WaitForStepTuneContinueAsync("調機 #2：推料定位完成，請按「下一步 (#)」迴轉至吸取角度", ct);
        }

        // 3. 迴轉至 +90° (Y3) 或 -90° (Y4)
        int rotaryY = isLeft ? Station3IoMap.Y3_RotaryB1 : Station3IoMap.Y4_RotaryB2;
        int otherRotaryY = isLeft ? Station3IoMap.Y4_RotaryB2 : Station3IoMap.Y3_RotaryB1;
        int rotaryX = isLeft ? Station3IoMap.X3_RotaryPlus90 : Station3IoMap.X4_RotaryMinus90;
        string angleText = isLeft ? "+90°" : "-90°";

        EmitStatus($"步驟 3：迴轉缸轉至 {angleText}...");
        await _forceY(otherRotaryY, false, ct);
        await _forceY(rotaryY, true, ct);
        await WaitUntilAsync(x => x[rotaryX], $"迴轉 {angleText} 端點", ct);

        if (isStepTune)
        {
            await WaitForStepTuneContinueAsync("調機 #3：迴轉到位，請按「下一步 (#)」下降並吸取", ct);
        }

        // 4. 先開真空 (Y6=OFF, Y5=ON)，再啟動升降下降 (Y7 -> X7) 並等待真空確認 (X5)
        EmitStatus("步驟 4：開啟真空 (Y5=ON, Y6=OFF) 並升降下降吸取...");
        await _forceY(Station3IoMap.Y6_VacuumRelease, false, ct);
        await _forceY(Station3IoMap.Y5_VacuumSuction, true, ct);

        await _forceY(Station3IoMap.Y7_LiftMotor, true, ct);
        await WaitUntilAsync(x => x[Station3IoMap.X7_LiftBottom], "升降下端點 X7", ct);
        await _forceY(Station3IoMap.Y7_LiftMotor, false, ct);

        await WaitUntilAsync(x => x[Station3IoMap.X5_VacuumPressure], "真空壓力開關 X5", ct);

        // 延遲確保真空完整吸住工件後再退回推料缸並往上
        if (_vacuumSettleDelayMs > 0)
        {
            EmitStatus($"步驟 4：真空已偵測 (X5=ON)，延遲 {_vacuumSettleDelayMs} ms 確保吸穩...");
            await Task.Delay(_vacuumSettleDelayMs, ct);
        }

        // 吸穩後先退回推料缸 (Y0=OFF -> 等待 X1=ON)，避免推料頭抵住工件導致吸不上去
        EmitStatus("步驟 5：推料缸退回後端點 (X1)...");
        await _forceY(Station3IoMap.Y0_PusherExtend, false, ct);
        await WaitUntilAsync(x => x[Station3IoMap.X1_PusherBack], "推料後端點 X1", ct);

        if (isStepTune)
        {
            await WaitForStepTuneContinueAsync("調機 #4：吸取且推料退回完成，請按「下一步 (#)」上升並轉至 0° 排料", ct);
        }

        // 6. 升降上升 (X6) + 迴轉至 0° (Y3+Y4)
        EmitStatus("步驟 6：升降上升至上位 (X6)...");
        await _forceY(Station3IoMap.Y7_LiftMotor, true, ct);
        await WaitUntilAsync(x => x[Station3IoMap.X6_LiftTop], "升降上端點 X6", ct);
        await _forceY(Station3IoMap.Y7_LiftMotor, false, ct);

        EmitStatus("步驟 7：迴轉至 0° 排料位置 (Y3+Y4)...");
        await _forceY(Station3IoMap.Y3_RotaryB1, true, ct);
        await _forceY(Station3IoMap.Y4_RotaryB2, true, ct);
        await WaitUntilAsync(x => x[Station3IoMap.X2_RotaryZero], "迴轉 0° 端點 X2", ct);

        if (isStepTune)
        {
            await WaitForStepTuneContinueAsync("調機 #5：已轉至 0°，請按「下一步 (#)」放料並回原點", ct);
        }

        // 7. 放料排料 (Y6) + 確認回原點
        EmitStatus("步驟 8：真空放料排料並確認回到機械原點...");
        await _forceY(Station3IoMap.Y5_VacuumSuction, false, ct);
        await _forceY(Station3IoMap.Y6_VacuumRelease, true, ct);
        await Task.Delay(300, ct);
        await _forceY(Station3IoMap.Y6_VacuumRelease, false, ct);

        await _forceY(Station3IoMap.Y0_PusherExtend, false, ct);
        await WaitUntilAsync(x => x[Station3IoMap.X1_PusherBack], "推料後端點 X1", ct);

        await _forceY(Station3IoMap.Y3_RotaryB1, false, ct);
        await _forceY(Station3IoMap.Y4_RotaryB2, false, ct);
        await _forceY(Station3IoMap.Y15_RedLamp, false, ct);
        await _forceY(Station3IoMap.Y17_GreenLamp, true, ct);

        EmitStatus("單一循環完成，已回到待機原點。");
    }

    private async Task WaitForStepTuneContinueAsync(string pausePrompt, CancellationToken ct)
    {
        _stepAdvanceTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        IsPausedAtTuneMarker = true;
        EmitStatus(pausePrompt);

        using CancellationTokenRegistration reg = ct.Register(() => _stepAdvanceTcs.TrySetCanceled(ct));
        await _stepAdvanceTcs.Task;
    }

    private async Task EnsureSafeAndNotEmsAsync(CancellationToken ct)
    {
        bool[] x = await _readX(ct);
        if (!x[Station3IoMap.X17_EmergencyStopNc])
        {
            throw new InvalidOperationException("緊急停止 (X17 EMS) 觸發中，無法啟動動作。");
        }
    }

    private async Task<bool[]> ReadXCheckedAsync(CancellationToken ct)
    {
        bool[] x = await _readX(ct);
        if (!x[Station3IoMap.X17_EmergencyStopNc])
        {
            await HandleEmergencyStopAsync();
            throw new InvalidOperationException("偵測到緊急停止 (X17 EMS=OFF)，已安全中止動作！");
        }
        return x;
    }

    private async Task HandleEmergencyStopAsync()
    {
        // 急停時關閉運動輸出，但若吸盤有吸附工件則保持 Y5 不可掉落
        try
        {
            bool[] x = await _readX(CancellationToken.None);
            bool[] y = await _readY(CancellationToken.None);

            await _forceY(Station3IoMap.Y0_PusherExtend, false, CancellationToken.None);
            await _forceY(Station3IoMap.Y3_RotaryB1, false, CancellationToken.None);
            await _forceY(Station3IoMap.Y4_RotaryB2, false, CancellationToken.None);
            await _forceY(Station3IoMap.Y7_LiftMotor, false, CancellationToken.None);
            await _forceY(Station3IoMap.Y15_RedLamp, false, CancellationToken.None);

            if (!x[Station3IoMap.X5_VacuumPressure] && !y[Station3IoMap.Y5_VacuumSuction])
            {
                await _forceY(Station3IoMap.Y5_VacuumSuction, false, CancellationToken.None);
            }
        }
        catch
        {
            // 盡力執行急停保護
        }
    }

    private async Task<bool[]> WaitUntilAsync(Func<bool[], bool> predicate, string waitTarget, CancellationToken ct)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(_stepTimeoutMs);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            bool[] x = await ReadXCheckedAsync(ct);
            if (predicate(x))
            {
                return x;
            }

            if (DateTime.UtcNow >= deadline)
            {
                throw new TimeoutException($"等待「{waitTarget}」逾時（超過 {_stepTimeoutMs} ms）。");
            }

            await Task.Delay(_pollDelayMs, ct);
        }
    }

    private void EmitStatus(string message) => StatusChanged?.Invoke(message);
}
