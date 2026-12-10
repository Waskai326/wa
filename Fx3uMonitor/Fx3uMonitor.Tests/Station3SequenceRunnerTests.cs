using Fx3uMonitor.Communication;
using Fx3uMonitor.Station3;
using Xunit;

namespace Fx3uMonitor.Tests;

public sealed class Station3SequenceRunnerTests
{
    private static (bool[] x, bool[] y) CreateInitialIo()
    {
        var x = new bool[Fx3uProtocol.PointCount];
        var y = new bool[Fx3uProtocol.PointCount];
        x[Station3IoMap.X1_PusherBack] = true;
        x[Station3IoMap.X6_LiftTop] = true;
        x[Station3IoMap.X17_EmergencyStopNc] = true;
        y[Station3IoMap.Y17_GreenLamp] = true;
        return (x, y);
    }

    [Fact]
    public async Task SingleCycle_LeftGroove_ExecutesExpectedSequenceAndReturnsHome()
    {
        (bool[] x, bool[] y) = CreateInitialIo();
        x[Station3IoMap.X10_DirectionSensor] = true; // 左側凹槽

        var runner = new Station3SequenceRunner(
            readX: _ => Task.FromResult((bool[])x.Clone()),
            readY: _ => Task.FromResult((bool[])y.Clone()),
            forceY: (idx, on, _) =>
            {
                y[idx] = on;
                // 模擬實體感測器隨輸出到位
                if (idx == Station3IoMap.Y0_PusherExtend)
                {
                    x[Station3IoMap.X0_PusherFront] = on;
                    x[Station3IoMap.X1_PusherBack] = !on;
                }
                else if (idx == Station3IoMap.Y3_RotaryB1 && on && !y[Station3IoMap.Y4_RotaryB2])
                {
                    x[Station3IoMap.X3_RotaryPlus90] = true;
                    x[Station3IoMap.X2_RotaryZero] = false;
                }
                else if (idx == Station3IoMap.Y4_RotaryB2 && on && y[Station3IoMap.Y3_RotaryB1])
                {
                    x[Station3IoMap.X3_RotaryPlus90] = false;
                    x[Station3IoMap.X2_RotaryZero] = true;
                }
                else if (idx == Station3IoMap.Y7_LiftMotor && on)
                {
                    bool atBottom = x[Station3IoMap.X7_LiftBottom];
                    x[Station3IoMap.X7_LiftBottom] = !atBottom;
                    x[Station3IoMap.X6_LiftTop] = atBottom;
                }
                else if (idx == Station3IoMap.Y5_VacuumSuction)
                {
                    x[Station3IoMap.X5_VacuumPressure] = on;
                }
                return Task.CompletedTask;
            },
            pollDelayMs: 10,
            stepTimeoutMs: 1500);

        string lastStatus = string.Empty;
        runner.StatusChanged += s => lastStatus = s;

        runner.StartSingleCycle();
        while (runner.IsRunning)
        {
            await Task.Delay(20);
        }

        Assert.Contains("單一循環完成", lastStatus);
        Assert.True(x[Station3IoMap.X1_PusherBack]);
        Assert.True(x[Station3IoMap.X6_LiftTop]);
        Assert.True(y[Station3IoMap.Y17_GreenLamp]);
        Assert.False(y[Station3IoMap.Y15_RedLamp]);
    }

    [Fact]
    public async Task EmergencyStop_WhenVacuumHolding_AbortsMotionAndKeepsVacuumOn()
    {
        (bool[] x, bool[] y) = CreateInitialIo();
        x[Station3IoMap.X5_VacuumPressure] = true;
        y[Station3IoMap.Y5_VacuumSuction] = true;
        x[Station3IoMap.X17_EmergencyStopNc] = false; // 急停觸發

        var runner = new Station3SequenceRunner(
            readX: _ => Task.FromResult((bool[])x.Clone()),
            readY: _ => Task.FromResult((bool[])y.Clone()),
            forceY: (idx, on, _) =>
            {
                y[idx] = on;
                return Task.CompletedTask;
            },
            pollDelayMs: 10,
            stepTimeoutMs: 1000);

        string lastStatus = string.Empty;
        runner.StatusChanged += s => lastStatus = s;

        runner.StartSingleCycle();
        while (runner.IsRunning)
        {
            await Task.Delay(20);
        }

        Assert.Contains("緊急停止", lastStatus);
        Assert.True(y[Station3IoMap.Y5_VacuumSuction]);
    }
}
