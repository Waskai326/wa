namespace Fx3uMonitor.Station3;

/// <summary>
/// 機電整合丙級第三題（方向判別與姿勢調整）X0~X17 與 Y0~Y17 索引對照常數。
/// 索引 0..7 對應 0~7，索引 8..15 對應八進位 10~17。
/// </summary>
public static class Station3IoMap
{
    // --- 輸入點位 (X) ---
    public const int X0_PusherFront = 0;       // a1: 推料缸前端點
    public const int X1_PusherBack = 1;        // a0: 推料缸後端點
    public const int X2_RotaryZero = 2;        // b0: 迴轉缸 0° 端點
    public const int X3_RotaryPlus90 = 3;      // b1: 迴轉缸 +90° 端點
    public const int X4_RotaryMinus90 = 4;     // b2: 迴轉缸 -90° 端點
    public const int X5_VacuumPressure = 5;    // ps1: 真空壓力開關
    public const int X6_LiftTop = 6;           // d0: 升降模組上端點
    public const int X7_LiftBottom = 7;        // d1: 升降模組下端點
    public const int X10_DirectionSensor = 8;  // s1: 料件方向感測器
    public const int X13_Cos1Mode = 11;        // COS1: 復歸模式(OFF) / 工作模式(ON)
    public const int X14_Cos2Left = 12;        // COS2_L: 指定功能(調機)
    public const int X15_Cos2Right = 13;       // COS2_R: 連續循環
    public const int X16_StartReset = 14;      // ST/RST: 啟動鈕 / 復歸鈕
    public const int X17_EmergencyStopNc = 15; // EMS: 緊急停止開關 (NC 接點，正常 ON / 急停 OFF)

    // --- 輸出點位 (Y) ---
    public const int Y0_PusherExtend = 0;      // A: 推料缸伸出
    public const int Y3_RotaryB1 = 3;          // B1: 迴轉缸轉至 0°/+90°
    public const int Y4_RotaryB2 = 4;          // B2: 迴轉缸轉至 0°/-90°
    public const int Y5_VacuumSuction = 5;     // C+: 真空吸盤吸
    public const int Y6_VacuumRelease = 6;     // C-: 真空吸盤放
    public const int Y7_LiftMotor = 7;         // R1: 升降模組馬達旋轉 (M+)
    public const int Y15_RedLamp = 13;         // RL: 紅燈 (運轉燈)
    public const int Y16_YellowLamp = 14;      // YL: 黃燈 (復歸燈)
    public const int Y17_GreenLamp = 15;       // GL: 綠燈 (待機燈)
}
