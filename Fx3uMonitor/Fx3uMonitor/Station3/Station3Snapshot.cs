namespace Fx3uMonitor.Station3;

public enum Station3MachineMode
{
    EmergencyStop,
    HomingIdle,
    HomingRunning,
    Standby,
    SingleCycleRunning,
    ContinuousCycleRunning,
    StepTuneRunning
}

public enum GrooveDirection
{
    Unknown,
    Left,
    Right
}

public enum RotaryAngleState
{
    Unknown,
    Zero,
    Plus90,
    Minus90
}

public enum LiftPositionState
{
    Moving,
    Top,
    Bottom
}

/// <summary>
/// 機丙第三題單次 PLC 掃描後的強型別機台狀態快照。
/// </summary>
public sealed record Station3Snapshot(
    bool IsEmergencyStopped,
    bool IsAtHome,
    bool CanManualOperate,
    Station3MachineMode MachineMode,
    string ModeDisplayText,
    GrooveDirection LiveDirection,
    GrooveDirection LatchedDirection,
    RotaryAngleState RotaryAngle,
    LiftPositionState LiftPosition,
    bool IsPusherFront,
    bool IsPusherBack,
    bool IsVacuumHolding,
    bool IsStartButtonPressed,
    bool RedLampOn,
    bool YellowLampOn,
    bool GreenLampOn,
    int StepIndex,
    string StepDescription,
    FlowchartModeTab ActiveFlowchartMode,
    string ActiveFlowchartStepId,
    int ContinuousCycleProgress,
    int TotalCompletedCount,
    int LeftGrooveCount,
    int RightGrooveCount);
