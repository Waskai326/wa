using Fx3uMonitor.Communication;

namespace Fx3uMonitor.Station3;

/// <summary>
/// 機丙第三題狀態追蹤器：依 X0~X17 與 Y0~Y17 即時推算機台模式、凹槽方向、姿勢、步進階段與完成計數。
/// </summary>
public sealed class Station3StateTracker
{
    public static readonly string[] StepNames =
    {
        "0. 待機 / 機械原點",
        "1. 推料缸推出定位",
        "2. 方向感測判別 (X10)",
        "3. 迴轉與下降吸取",
        "4. 上升並轉至 0° 排料",
        "5. 排料釋放與退回原點"
    };

    private GrooveDirection _latchedDirection = GrooveDirection.Unknown;
    private bool _cycleSeenFeed;
    private bool _cycleSeenVacuum;
    private bool _cycleSeenZeroRelease;
    private int _continuousCycleProgress;

    public int TotalCompletedCount { get; private set; }
    public int LeftGrooveCount { get; private set; }
    public int RightGrooveCount { get; private set; }

    /// <summary>
    /// 若實機 X10 感測器極性相反，可設為 true 反轉左/右凹槽判別。
    /// </summary>
    public bool InvertDirectionSensor { get; set; }

    public void ResetCounts()
    {
        TotalCompletedCount = 0;
        LeftGrooveCount = 0;
        RightGrooveCount = 0;
        _continuousCycleProgress = 0;
    }

    public Station3Snapshot Update(bool[] x, bool[] y, SequenceRunMode activeSequenceMode = SequenceRunMode.None)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);

        if (x.Length < Fx3uProtocol.PointCount || y.Length < Fx3uProtocol.PointCount)
        {
            throw new ArgumentException("X/Y 狀態陣列長度必須為 16 點。");
        }

        // X17 為 NC 接點：正常 ON，按下急停時變為 OFF
        bool isEms = !x[Station3IoMap.X17_EmergencyStopNc];
        bool isPusherFront = x[Station3IoMap.X0_PusherFront];
        bool isPusherBack = x[Station3IoMap.X1_PusherBack];
        bool isVacuumHolding = x[Station3IoMap.X5_VacuumPressure];
        bool isLiftTop = x[Station3IoMap.X6_LiftTop];
        bool isLiftBottom = x[Station3IoMap.X7_LiftBottom];
        bool isRotaryZero = x[Station3IoMap.X2_RotaryZero];

        bool isAtHome = isPusherBack && isLiftTop && !y[Station3IoMap.Y5_VacuumSuction];
        bool canManualOperate = !isEms;

        RotaryAngleState rotaryAngle = ResolveRotaryAngle(x);
        LiftPositionState liftPosition = ResolveLiftPosition(isLiftTop, isLiftBottom);

        // 實機規格：X10 感測到凹槽不會亮 (OFF) = 右側凹槽；未感測到凹槽恆亮 (ON) = 左側凹槽
        bool rawDirectionBit = x[Station3IoMap.X10_DirectionSensor];
        bool isLeftSignal = InvertDirectionSensor ? !rawDirectionBit : rawDirectionBit;
        GrooveDirection liveDirection = isPusherFront
            ? (isLeftSignal ? GrooveDirection.Left : GrooveDirection.Right)
            : GrooveDirection.Unknown;

        if (!isEms)
        {
            TrackCycleAndCounts(
                isPusherFront: isPusherFront,
                isVacuumHolding: isVacuumHolding,
                isRotaryZero: isRotaryZero,
                isAtHome: isAtHome,
                isReleaseActive: y[Station3IoMap.Y6_VacuumRelease],
                isContinuousMode: x[Station3IoMap.X13_Cos1Mode] && x[Station3IoMap.X15_Cos2Right],
                isRotaryLeftActive: (y[Station3IoMap.Y3_RotaryB1] && !y[Station3IoMap.Y4_RotaryB2]) || x[Station3IoMap.X3_RotaryPlus90],
                isRotaryRightActive: (y[Station3IoMap.Y4_RotaryB2] && !y[Station3IoMap.Y3_RotaryB1]) || x[Station3IoMap.X4_RotaryMinus90],
                liveDirection: liveDirection);
        }

        (Station3MachineMode mode, string modeText) = ResolveMachineMode(isEms, x, y);
        int stepIndex = ResolveStepIndex(isEms, isAtHome, isPusherFront, isVacuumHolding, isRotaryZero, isLiftBottom, x, y);
        string stepDescription = StepNames[stepIndex];
        (FlowchartModeTab flowchartMode, string flowchartStepId) = ResolveFlowchartPosition(
            mode, activeSequenceMode, stepIndex, x, y, _latchedDirection, _continuousCycleProgress);

        return new Station3Snapshot(
            IsEmergencyStopped: isEms,
            IsAtHome: isAtHome,
            CanManualOperate: canManualOperate,
            MachineMode: mode,
            ModeDisplayText: modeText,
            LiveDirection: liveDirection,
            LatchedDirection: _latchedDirection,
            RotaryAngle: rotaryAngle,
            LiftPosition: liftPosition,
            IsPusherFront: isPusherFront,
            IsPusherBack: isPusherBack,
            IsVacuumHolding: isVacuumHolding,
            IsStartButtonPressed: x[Station3IoMap.X16_StartReset],
            RedLampOn: y[Station3IoMap.Y15_RedLamp],
            YellowLampOn: y[Station3IoMap.Y16_YellowLamp],
            GreenLampOn: y[Station3IoMap.Y17_GreenLamp],
            StepIndex: stepIndex,
            StepDescription: stepDescription,
            ActiveFlowchartMode: flowchartMode,
            ActiveFlowchartStepId: flowchartStepId,
            ContinuousCycleProgress: _continuousCycleProgress,
            TotalCompletedCount: TotalCompletedCount,
            LeftGrooveCount: LeftGrooveCount,
            RightGrooveCount: RightGrooveCount);
    }

    private void TrackCycleAndCounts(
        bool isPusherFront,
        bool isVacuumHolding,
        bool isRotaryZero,
        bool isAtHome,
        bool isReleaseActive,
        bool isContinuousMode,
        bool isRotaryLeftActive,
        bool isRotaryRightActive,
        GrooveDirection liveDirection)
    {
        if (isPusherFront)
        {
            _cycleSeenFeed = true;
            if (_latchedDirection == GrooveDirection.Unknown && liveDirection != GrooveDirection.Unknown)
            {
                _latchedDirection = liveDirection;
            }
        }

        if (_cycleSeenFeed && isRotaryLeftActive)
        {
            _latchedDirection = GrooveDirection.Left;
        }
        else if (_cycleSeenFeed && isRotaryRightActive)
        {
            _latchedDirection = GrooveDirection.Right;
        }

        if (_cycleSeenFeed && isVacuumHolding)
        {
            _cycleSeenVacuum = true;
        }

        if (_cycleSeenVacuum && isRotaryZero && (isReleaseActive || !isVacuumHolding))
        {
            _cycleSeenZeroRelease = true;
        }

        if (_cycleSeenFeed && _cycleSeenVacuum && _cycleSeenZeroRelease && isAtHome)
        {
            TotalCompletedCount++;
            if (isContinuousMode)
            {
                _continuousCycleProgress = (_continuousCycleProgress % 4) + 1;
            }

            if (_latchedDirection == GrooveDirection.Left)
            {
                LeftGrooveCount++;
            }
            else if (_latchedDirection == GrooveDirection.Right)
            {
                RightGrooveCount++;
            }

            _cycleSeenFeed = false;
            _cycleSeenVacuum = false;
            _cycleSeenZeroRelease = false;
            _latchedDirection = GrooveDirection.Unknown;
        }
    }

    private static (FlowchartModeTab Mode, string StepId) ResolveFlowchartPosition(
        Station3MachineMode mode,
        SequenceRunMode activeSequenceMode,
        int stepIndex,
        bool[] x,
        bool[] y,
        GrooveDirection latchedDirection,
        int continuousProgress)
    {
        bool isWorkMode = x[Station3IoMap.X13_Cos1Mode];
        bool isStepTune = x[Station3IoMap.X14_Cos2Left];
        bool isContinuous = x[Station3IoMap.X15_Cos2Right];

        if (activeSequenceMode == SequenceRunMode.Homing)
        {
            isWorkMode = false;
        }
        else if (activeSequenceMode == SequenceRunMode.SingleCycle)
        {
            isWorkMode = true;
            isStepTune = false;
            isContinuous = false;
        }
        else if (activeSequenceMode == SequenceRunMode.ContinuousCycle)
        {
            isWorkMode = true;
            isStepTune = false;
            isContinuous = true;
        }
        else if (activeSequenceMode == SequenceRunMode.StepTune)
        {
            isWorkMode = true;
            isStepTune = true;
            isContinuous = false;
        }

        if (!isWorkMode || mode is Station3MachineMode.HomingIdle or Station3MachineMode.HomingRunning)
        {
            if (mode == Station3MachineMode.HomingIdle && !y[Station3IoMap.Y16_YellowLamp])
            {
                bool atHome = x[Station3IoMap.X1_PusherBack] && x[Station3IoMap.X6_LiftTop] && !y[Station3IoMap.Y5_VacuumSuction];
                return (FlowchartModeTab.Homing, atHome ? "H0" : "H1");
            }

            if (y[Station3IoMap.Y5_VacuumSuction]) return (FlowchartModeTab.Homing, "H2");
            if (!x[Station3IoMap.X6_LiftTop]) return (FlowchartModeTab.Homing, "H3");
            if (!x[Station3IoMap.X1_PusherBack]) return (FlowchartModeTab.Homing, "H4");
            return y[Station3IoMap.Y16_YellowLamp]
                ? (FlowchartModeTab.Homing, "H1")
                : (FlowchartModeTab.Homing, "H5");
        }

        if (isStepTune)
        {
            string stepId = stepIndex switch
            {
                0 => "T0",
                1 => "T1",
                2 => "T2",
                3 => "T3",
                4 => "T4",
                _ => "T5"
            };
            return (FlowchartModeTab.StepTune, stepId);
        }

        if (isContinuous)
        {
            if (stepIndex == 0)
            {
                if (continuousProgress >= 4 && y[Station3IoMap.Y17_GreenLamp])
                {
                    return (FlowchartModeTab.Continuous, "C7");
                }
                return y[Station3IoMap.Y15_RedLamp]
                    ? (FlowchartModeTab.Continuous, "C1")
                    : (FlowchartModeTab.Continuous, "C0");
            }

            string stepId = stepIndex switch
            {
                1 or 2 => "C2",
                3 => "C3",
                4 => "C4",
                5 => "C5",
                _ => "C0"
            };
            return (FlowchartModeTab.Continuous, stepId);
        }

        // 單一循環模式
        if (stepIndex == 0)
        {
            return y[Station3IoMap.Y15_RedLamp]
                ? (FlowchartModeTab.Single, "S1")
                : (FlowchartModeTab.Single, "S0");
        }

        if (stepIndex == 1) return (FlowchartModeTab.Single, "S2");
        if (stepIndex == 2) return (FlowchartModeTab.Single, "S3");
        if (stepIndex == 3)
        {
            bool isDescendingOrHolding =
                x[Station3IoMap.X7_LiftBottom]
                || x[Station3IoMap.X5_VacuumPressure]
                || y[Station3IoMap.Y7_LiftMotor];

            if (isDescendingOrHolding)
            {
                return (FlowchartModeTab.Single, "S5");
            }

            bool isPlus90 = (y[Station3IoMap.Y3_RotaryB1] && !y[Station3IoMap.Y4_RotaryB2])
                || x[Station3IoMap.X3_RotaryPlus90]
                || latchedDirection == GrooveDirection.Left;
            if (isPlus90)
            {
                return (FlowchartModeTab.Single, "S4_L");
            }

            bool isMinus90 = (y[Station3IoMap.Y4_RotaryB2] && !y[Station3IoMap.Y3_RotaryB1])
                || x[Station3IoMap.X4_RotaryMinus90]
                || latchedDirection == GrooveDirection.Right;
            if (isMinus90)
            {
                return (FlowchartModeTab.Single, "S4_R");
            }

            return (FlowchartModeTab.Single, "S3");
        }
        if (stepIndex == 4)
        {
            return x[Station3IoMap.X2_RotaryZero]
                ? (FlowchartModeTab.Single, "S7")
                : (FlowchartModeTab.Single, "S6");
        }

        return (FlowchartModeTab.Single, "S8");
    }

    private int ResolveStepIndex(
        bool isEms,
        bool isAtHome,
        bool isPusherFront,
        bool isVacuumHolding,
        bool isRotaryZero,
        bool isLiftBottom,
        bool[] x,
        bool[] y)
    {
        if (isEms)
        {
            if (_cycleSeenZeroRelease) return 5;
            if (_cycleSeenVacuum && isRotaryZero) return 4;
            if (_cycleSeenVacuum || isLiftBottom) return 3;
            if (isPusherFront) return 2;
            return _cycleSeenFeed ? 1 : 0;
        }

        if (_cycleSeenZeroRelease && !isAtHome)
        {
            return 5;
        }

        if (_cycleSeenVacuum && isRotaryZero)
        {
            return 4;
        }

        bool isRotaryActive =
            (y[Station3IoMap.Y3_RotaryB1] ^ y[Station3IoMap.Y4_RotaryB2])
            || x[Station3IoMap.X3_RotaryPlus90]
            || x[Station3IoMap.X4_RotaryMinus90];

        if (_cycleSeenVacuum || isLiftBottom || isRotaryActive || y[Station3IoMap.Y5_VacuumSuction] || y[Station3IoMap.Y7_LiftMotor])
        {
            return 3;
        }

        if (isPusherFront)
        {
            return 2;
        }

        if (y[Station3IoMap.Y0_PusherExtend] || _cycleSeenFeed)
        {
            return 1;
        }

        return 0;
    }

    private static (Station3MachineMode Mode, string Text) ResolveMachineMode(bool isEms, bool[] x, bool[] y)
    {
        if (isEms)
        {
            return (Station3MachineMode.EmergencyStop, "緊急停止 (EMS 觸發)");
        }

        bool isWorkMode = x[Station3IoMap.X13_Cos1Mode];
        bool isRedOn = y[Station3IoMap.Y15_RedLamp];
        bool isYellowOn = y[Station3IoMap.Y16_YellowLamp];
        bool isGreenOn = y[Station3IoMap.Y17_GreenLamp];

        if (!isWorkMode)
        {
            return isYellowOn
                ? (Station3MachineMode.HomingRunning, "復歸模式 — 自動復歸中 (YL 閃爍)")
                : (Station3MachineMode.HomingIdle, "復歸模式 — 等待按下 ST/RST 復歸");
        }

        bool isStepTune = x[Station3IoMap.X14_Cos2Left];
        bool isContinuous = x[Station3IoMap.X15_Cos2Right];

        if (!isRedOn && isGreenOn)
        {
            string subMode = isStepTune ? "調機" : isContinuous ? "連續循環" : "單一循環";
            return (Station3MachineMode.Standby, $"工作模式 ({subMode}) — 待機中");
        }

        if (isStepTune)
        {
            return (Station3MachineMode.StepTuneRunning, "工作模式 — 調機功能運轉中");
        }

        if (isContinuous)
        {
            return (Station3MachineMode.ContinuousCycleRunning, "工作模式 — 連續循環運轉中");
        }

        return (Station3MachineMode.SingleCycleRunning, "工作模式 — 單一循環運轉中");
    }

    private static RotaryAngleState ResolveRotaryAngle(bool[] x)
    {
        if (x[Station3IoMap.X2_RotaryZero]) return RotaryAngleState.Zero;
        if (x[Station3IoMap.X3_RotaryPlus90]) return RotaryAngleState.Plus90;
        if (x[Station3IoMap.X4_RotaryMinus90]) return RotaryAngleState.Minus90;
        return RotaryAngleState.Unknown;
    }

    private static LiftPositionState ResolveLiftPosition(bool isLiftTop, bool isLiftBottom)
    {
        if (isLiftTop && !isLiftBottom) return LiftPositionState.Top;
        if (isLiftBottom && !isLiftTop) return LiftPositionState.Bottom;
        return LiftPositionState.Moving;
    }
}
