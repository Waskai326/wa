namespace Fx3uMonitor.Station3;

public enum FlowchartModeTab
{
    Homing,
    Single,
    Continuous,
    StepTune
}

public enum FlowchartNodeShape
{
    Terminal,
    Process,
    Decision
}

public sealed record FlowchartStepDefinition(
    string Id,
    FlowchartModeTab Mode,
    string Title,
    string Subtitle,
    FlowchartNodeShape Shape,
    bool HasTunePauseMarker = false,
    string BranchTag = "");

/// <summary>
/// 機電整合丙級第三題題庫四大模式（賦歸、單一、連續、指定）之完整流程節點定義。
/// </summary>
public static class Station3FlowchartCatalog
{
    public static readonly IReadOnlyList<FlowchartStepDefinition> HomingSteps =
    [
        new("H0", FlowchartModeTab.Homing, "復歸模式待機", "COS1 左切復歸 (X13=OFF)，等待按下 ST/RST", FlowchartNodeShape.Terminal),
        new("H1", FlowchartModeTab.Homing, "啟動復歸與閃燈", "按下 ST/RST (X16)，復歸燈 YL (Y16) 0.5s 亮/滅閃爍", FlowchartNodeShape.Process),
        new("H2", FlowchartModeTab.Homing, "真空吸盤確認釋放", "關閉真空吸取 (Y5=OFF)，確認無吸持或釋放", FlowchartNodeShape.Process),
        new("H3", FlowchartModeTab.Homing, "升降模組回上位", "升降馬達 M+ (Y7) 復歸至上端點 d0 (X6=ON)", FlowchartNodeShape.Process),
        new("H4", FlowchartModeTab.Homing, "推料與迴轉安全歸位", "推料缸退回後端點 a0 (X1=ON)，迴轉缸安全定位", FlowchartNodeShape.Process),
        new("H5", FlowchartModeTab.Homing, "原點完成停止", "YL 閃爍滿 3 秒以上且達機械原點 → 自動停止回待機", FlowchartNodeShape.Terminal)
    ];

    public static readonly IReadOnlyList<FlowchartStepDefinition> SingleSteps =
    [
        new("S0", FlowchartModeTab.Single, "機械原點待機", "COS1=工作、COS2=單一；GL (Y17) 亮、RL 滅", FlowchartNodeShape.Terminal),
        new("S1", FlowchartModeTab.Single, "按下 ST/RST 啟動", "RL (Y15) 亮、GL (Y17) 滅，開始單一循環", FlowchartNodeShape.Process, HasTunePauseMarker: true),
        new("S2", FlowchartModeTab.Single, "推料缸推出定位", "推料缸 A (Y0) 伸出至前端點 a1 (X0=ON)", FlowchartNodeShape.Process, HasTunePauseMarker: true),
        new("S3", FlowchartModeTab.Single, "s1 (X10) 判別凹槽方向", "X10 持續亮=左側 (+90°) / 亮兩次以上=右側 (-90°)", FlowchartNodeShape.Decision),
        new("S4_L", FlowchartModeTab.Single, "左側：迴轉至 +90°", "迴轉缸轉至 +90° 可吸取方向 (b1 X3=ON)", FlowchartNodeShape.Process, HasTunePauseMarker: true, BranchTag: "Left"),
        new("S4_R", FlowchartModeTab.Single, "右側：迴轉至 -90°", "迴轉缸轉至 -90° 可吸取方向 (b2 X4=ON)", FlowchartNodeShape.Process, HasTunePauseMarker: true, BranchTag: "Right"),
        new("S5", FlowchartModeTab.Single, "下降並真空吸取", "升降至下位 d1 (X7=ON)，吸盤 C+ (Y5) 吸取 (ps1 X5=ON)", FlowchartNodeShape.Process, HasTunePauseMarker: true),
        new("S6", FlowchartModeTab.Single, "升降上升至上位", "升降模組上升至上端點 d0 (X6=ON)", FlowchartNodeShape.Process, HasTunePauseMarker: true),
        new("S7", FlowchartModeTab.Single, "迴轉至 0° 排料位置", "Y3 與 Y4 同時啟動，轉至 0° (b0 X2=ON)", FlowchartNodeShape.Process, HasTunePauseMarker: true),
        new("S8", FlowchartModeTab.Single, "放料排料與退回", "吸盤 C- (Y6) 放料由斜坡排出，推料缸退回 a0 (X1)", FlowchartNodeShape.Process, HasTunePauseMarker: true),
        new("S9", FlowchartModeTab.Single, "單一循環完成", "機構回機械原點，GL (Y17) 亮、RL (Y15) 滅", FlowchartNodeShape.Terminal)
    ];

    public static readonly IReadOnlyList<FlowchartStepDefinition> ContinuousSteps =
    [
        new("C0", FlowchartModeTab.Continuous, "連續循環待機", "COS1=工作、COS2_R=連續 (X15=ON)；GL 亮", FlowchartNodeShape.Terminal),
        new("C1", FlowchartModeTab.Continuous, "按下 ST/RST 啟動", "RL (Y15) 亮、GL (Y17) 滅（運轉中切換無效）", FlowchartNodeShape.Process),
        new("C2", FlowchartModeTab.Continuous, "推料定位與方向判別", "推料至 a1 (X0=ON)，s1 (X10) 判別凹槽左/右", FlowchartNodeShape.Process),
        new("C3", FlowchartModeTab.Continuous, "迴轉、下降與吸取", "轉至 +90°/-90° → 下降 d1 (X7) → 吸取 C+ (Y5, X5)", FlowchartNodeShape.Process),
        new("C4", FlowchartModeTab.Continuous, "上升、轉 0° 並排料", "上升 d0 (X6) → Y3+Y4 轉 0° (X2) → 放料 C- (Y6)", FlowchartNodeShape.Process),
        new("C5", FlowchartModeTab.Continuous, "回原點並累計件數", "機構回原點 (a0 X1, d0 X6)，完成件數 +1", FlowchartNodeShape.Process),
        new("C6", FlowchartModeTab.Continuous, "是否完成 4 個工件？", "未滿 4 件 → 自動回「推料定位」執行下一件", FlowchartNodeShape.Decision),
        new("C7", FlowchartModeTab.Continuous, "連續循環結束", "完成 4 個工件，RL 滅、GL 亮回到待機狀態", FlowchartNodeShape.Terminal)
    ];

    public static readonly IReadOnlyList<FlowchartStepDefinition> StepTuneSteps =
    [
        new("T0", FlowchartModeTab.StepTune, "調機功能待機", "COS1=工作、COS2_L=指定功能 (X14=ON)", FlowchartNodeShape.Terminal),
        new("T1", FlowchartModeTab.StepTune, "第 1 段：推料定位 #", "按 ST/RST → 推料伸出至 a1 (X0) 後於 # 暫停", FlowchartNodeShape.Process, HasTunePauseMarker: true),
        new("T2", FlowchartModeTab.StepTune, "第 2 段：判別與迴轉 #", "再按 ST/RST → s1 判別方向並轉至 +90°/-90° 後於 # 暫停", FlowchartNodeShape.Process, HasTunePauseMarker: true),
        new("T3", FlowchartModeTab.StepTune, "第 3 段：下降吸取 #", "再按 ST/RST → 下降 d1 (X7) 並吸取 (Y5, X5) 後於 # 暫停", FlowchartNodeShape.Process, HasTunePauseMarker: true),
        new("T4", FlowchartModeTab.StepTune, "第 4 段：上升轉 0° #", "再按 ST/RST → 上升 d0 (X6) 並 Y3+Y4 轉 0° (X2) 於 # 暫停", FlowchartNodeShape.Process, HasTunePauseMarker: true),
        new("T5", FlowchartModeTab.StepTune, "第 5 段：排料回原點", "再按 ST/RST → 放料 (Y6) 並退回原點，完成調機流程", FlowchartNodeShape.Terminal)
    ];

    public static IReadOnlyList<FlowchartStepDefinition> GetSteps(FlowchartModeTab mode) => mode switch
    {
        FlowchartModeTab.Homing => HomingSteps,
        FlowchartModeTab.Single => SingleSteps,
        FlowchartModeTab.Continuous => ContinuousSteps,
        FlowchartModeTab.StepTune => StepTuneSteps,
        _ => SingleSteps
    };
}
