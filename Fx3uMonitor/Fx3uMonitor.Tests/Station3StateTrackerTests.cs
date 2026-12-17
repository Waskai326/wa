using Fx3uMonitor.Communication;
using Fx3uMonitor.Station3;
using Xunit;

namespace Fx3uMonitor.Tests;

public sealed class Station3StateTrackerTests
{
    private static bool[] CreateIoArray() => new bool[Fx3uProtocol.PointCount];

    private static (bool[] x, bool[] y) CreateNormalStandbyIo()
    {
        bool[] x = CreateIoArray();
        bool[] y = CreateIoArray();
        x[Station3IoMap.X1_PusherBack] = true;
        x[Station3IoMap.X6_LiftTop] = true;
        x[Station3IoMap.X13_Cos1Mode] = true;         // 工作模式
        x[Station3IoMap.X17_EmergencyStopNc] = true;  // NC 正常閉合
        y[Station3IoMap.Y17_GreenLamp] = true;        // GL 待機燈
        return (x, y);
    }

    [Fact]
    public void EmergencyStop_WhenX17IsOff_LocksManualOperationAndReportsEmsMode()
    {
        var tracker = new Station3StateTracker();
        (bool[] x, bool[] y) = CreateNormalStandbyIo();
        x[Station3IoMap.X17_EmergencyStopNc] = false;

        Station3Snapshot snapshot = tracker.Update(x, y);

        Assert.True(snapshot.IsEmergencyStopped);
        Assert.False(snapshot.CanManualOperate);
        Assert.Equal(Station3MachineMode.EmergencyStop, snapshot.MachineMode);
    }

    [Fact]
    public void HomeCondition_RequiresPusherBackLiftTopAndVacuumOff()
    {
        var tracker = new Station3StateTracker();
        (bool[] x, bool[] y) = CreateNormalStandbyIo();

        Assert.True(tracker.Update(x, y).IsAtHome);

        y[Station3IoMap.Y5_VacuumSuction] = true;
        Assert.False(tracker.Update(x, y).IsAtHome);

        y[Station3IoMap.Y5_VacuumSuction] = false;
        x[Station3IoMap.X6_LiftTop] = false;
        Assert.False(tracker.Update(x, y).IsAtHome);
    }

    [Fact]
    public void CompleteCycle_LeftAndRightGrooves_IncrementCountsAccurately()
    {
        var tracker = new Station3StateTracker();

        // 1. 待機原點
        (bool[] x, bool[] y) = CreateNormalStandbyIo();
        Station3Snapshot s0 = tracker.Update(x, y);
        Assert.Equal(0, s0.StepIndex);
        Assert.Equal(0, s0.TotalCompletedCount);

        // 2. 推料到達前端 (X0=ON) 且 X10=ON (左側凹槽)
        x[Station3IoMap.X1_PusherBack] = false;
        x[Station3IoMap.X0_PusherFront] = true;
        x[Station3IoMap.X10_DirectionSensor] = true;
        y[Station3IoMap.Y17_GreenLamp] = false;
        y[Station3IoMap.Y15_RedLamp] = true;
        Station3Snapshot s2 = tracker.Update(x, y);
        Assert.Equal(2, s2.StepIndex);
        Assert.Equal(GrooveDirection.Left, s2.LatchedDirection);

        // 3. 旋轉 +90° 並吸取工件 (X5=ON)
        x[Station3IoMap.X0_PusherFront] = false;
        x[Station3IoMap.X3_RotaryPlus90] = true;
        x[Station3IoMap.X5_VacuumPressure] = true;
        y[Station3IoMap.Y5_VacuumSuction] = true;
        Station3Snapshot s3 = tracker.Update(x, y);
        Assert.Equal(3, s3.StepIndex);

        // 4. 上升並旋轉至 0° 排料位 (X2=ON)
        x[Station3IoMap.X3_RotaryPlus90] = false;
        x[Station3IoMap.X2_RotaryZero] = true;
        Station3Snapshot s4 = tracker.Update(x, y);
        Assert.Equal(4, s4.StepIndex);

        // 5. 於 0° 放料 (Y6=ON, X5=OFF)
        y[Station3IoMap.Y5_VacuumSuction] = false;
        y[Station3IoMap.Y6_VacuumRelease] = true;
        x[Station3IoMap.X5_VacuumPressure] = false;
        Station3Snapshot s5 = tracker.Update(x, y);
        Assert.Equal(5, s5.StepIndex);

        // 6. 回到機械原點 -> 累計完成 1 次 (左側凹槽)
        (x, y) = CreateNormalStandbyIo();
        Station3Snapshot doneLeft = tracker.Update(x, y);
        Assert.Equal(1, doneLeft.TotalCompletedCount);
        Assert.Equal(1, doneLeft.LeftGrooveCount);
        Assert.Equal(0, doneLeft.RightGrooveCount);

        // 7. 第二次循環：X10=OFF (右側凹槽)
        x[Station3IoMap.X1_PusherBack] = false;
        x[Station3IoMap.X0_PusherFront] = true;
        x[Station3IoMap.X10_DirectionSensor] = false;
        tracker.Update(x, y);

        x[Station3IoMap.X0_PusherFront] = false;
        x[Station3IoMap.X5_VacuumPressure] = true;
        tracker.Update(x, y);

        x[Station3IoMap.X2_RotaryZero] = true;
        x[Station3IoMap.X5_VacuumPressure] = false;
        y[Station3IoMap.Y6_VacuumRelease] = true;
        tracker.Update(x, y);

        (x, y) = CreateNormalStandbyIo();
        Station3Snapshot doneRight = tracker.Update(x, y);
        Assert.Equal(2, doneRight.TotalCompletedCount);
        Assert.Equal(1, doneRight.LeftGrooveCount);
        Assert.Equal(1, doneRight.RightGrooveCount);

        // 8. 計數歸零
        tracker.ResetCounts();
        Assert.Equal(0, tracker.TotalCompletedCount);
        Assert.Equal(0, tracker.LeftGrooveCount);
        Assert.Equal(0, tracker.RightGrooveCount);
    }

    [Fact]
    public void InvertDirectionSensor_FlipsLeftAndRightClassification()
    {
        var tracker = new Station3StateTracker { InvertDirectionSensor = true };
        (bool[] x, bool[] y) = CreateNormalStandbyIo();
        x[Station3IoMap.X0_PusherFront] = true;
        x[Station3IoMap.X10_DirectionSensor] = true; // 預設為 Left，反轉後為 Right

        Station3Snapshot snapshot = tracker.Update(x, y);

        Assert.Equal(GrooveDirection.Right, snapshot.LiveDirection);
        Assert.Equal(GrooveDirection.Right, snapshot.LatchedDirection);
    }

    [Fact]
    public void FlowchartPosition_TracksAllFourModesAccurately()
    {
        // 1. 賦歸模式 (COS1=OFF)
        var homingTracker = new Station3StateTracker();
        (bool[] x, bool[] y) = CreateNormalStandbyIo();
        x[Station3IoMap.X13_Cos1Mode] = false;
        y[Station3IoMap.Y17_GreenLamp] = false;
        y[Station3IoMap.Y16_YellowLamp] = true;
        Station3Snapshot homingSnap = homingTracker.Update(x, y);
        Assert.Equal(FlowchartModeTab.Homing, homingSnap.ActiveFlowchartMode);
        Assert.Equal("H1", homingSnap.ActiveFlowchartStepId);

        // 2. 指定功能調機模式 (COS1=ON, COS2_L=ON)
        var tuneTracker = new Station3StateTracker();
        (x, y) = CreateNormalStandbyIo();
        x[Station3IoMap.X14_Cos2Left] = true;
        x[Station3IoMap.X0_PusherFront] = true;
        Station3Snapshot tuneSnap = tuneTracker.Update(x, y);
        Assert.Equal(FlowchartModeTab.StepTune, tuneSnap.ActiveFlowchartMode);
        Assert.Equal("T2", tuneSnap.ActiveFlowchartStepId);

        // 3. 連續循環模式 (COS1=ON, COS2_R=ON)
        var contTracker = new Station3StateTracker();
        (x, y) = CreateNormalStandbyIo();
        x[Station3IoMap.X15_Cos2Right] = true;
        y[Station3IoMap.Y17_GreenLamp] = false;
        y[Station3IoMap.Y15_RedLamp] = true;
        Station3Snapshot contSnap = contTracker.Update(x, y);
        Assert.Equal(FlowchartModeTab.Continuous, contSnap.ActiveFlowchartMode);
        Assert.Equal("C1", contSnap.ActiveFlowchartStepId);

        // 4. 單一循環模式左側分支 (+90° -> S4_L, X10=ON) 與右側分支 (-90° -> S4_R, X10=OFF)
        var singleLeftTracker = new Station3StateTracker();
        (x, y) = CreateNormalStandbyIo();
        x[Station3IoMap.X1_PusherBack] = false;
        x[Station3IoMap.X0_PusherFront] = true;
        x[Station3IoMap.X10_DirectionSensor] = true;
        singleLeftTracker.Update(x, y, SequenceRunMode.SingleCycle);

        x[Station3IoMap.X0_PusherFront] = false;
        x[Station3IoMap.X3_RotaryPlus90] = true;
        y[Station3IoMap.Y3_RotaryB1] = true;
        y[Station3IoMap.Y5_VacuumSuction] = true; // 步驟四先開真空不應跳過 S4_L
        Station3Snapshot singleLeftSnap = singleLeftTracker.Update(x, y, SequenceRunMode.SingleCycle);
        Assert.Equal(FlowchartModeTab.Single, singleLeftSnap.ActiveFlowchartMode);
        Assert.Equal("S4_L", singleLeftSnap.ActiveFlowchartStepId);

        var singleRightTracker = new Station3StateTracker();
        (x, y) = CreateNormalStandbyIo();
        x[Station3IoMap.X1_PusherBack] = false;
        x[Station3IoMap.X0_PusherFront] = true;
        x[Station3IoMap.X10_DirectionSensor] = false;
        singleRightTracker.Update(x, y, SequenceRunMode.SingleCycle);

        x[Station3IoMap.X0_PusherFront] = false;
        x[Station3IoMap.X4_RotaryMinus90] = true;
        y[Station3IoMap.Y4_RotaryB2] = true;
        y[Station3IoMap.Y5_VacuumSuction] = true;
        Station3Snapshot singleRightSnap = singleRightTracker.Update(x, y, SequenceRunMode.SingleCycle);
        Assert.Equal(FlowchartModeTab.Single, singleRightSnap.ActiveFlowchartMode);
        Assert.Equal("S4_R", singleRightSnap.ActiveFlowchartStepId);
    }

    [Fact]
    public void FlowchartCatalog_ContainsAllFourModesWithExpectedSteps()
    {
        Assert.Equal(6, Station3FlowchartCatalog.GetSteps(FlowchartModeTab.Homing).Count);
        Assert.Equal(11, Station3FlowchartCatalog.GetSteps(FlowchartModeTab.Single).Count);
        Assert.Equal(8, Station3FlowchartCatalog.GetSteps(FlowchartModeTab.Continuous).Count);
        Assert.Equal(6, Station3FlowchartCatalog.GetSteps(FlowchartModeTab.StepTune).Count);
    }
}
