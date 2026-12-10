using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Fx3uMonitor.Controls;

/// <summary>
/// 自訂圓形指示燈控制項（ON 亮綠燈；OFF 熄滅呈深灰色）。
/// </summary>
public sealed class StatusLamp : Control
{
    private static readonly Color OnFillColor = Color.LimeGreen;
    private static readonly Color OnBorderColor = Color.FromArgb(30, 150, 30);
    private static readonly Color OnHighlightColor = Color.FromArgb(180, 235, 255, 235);

    private static readonly Color OffFillColor = Color.FromArgb(52, 56, 64);
    private static readonly Color OffBorderColor = Color.FromArgb(90, 96, 108);

    private bool _isOn;

    public StatusLamp()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint
            | ControlStyles.SupportsTransparentBackColor,
            true);

        Size = new Size(26, 26);
        BackColor = Color.Transparent;
    }

    /// <summary>
    /// 取得或設定指示燈狀態（true 為亮綠燈，false 為熄滅）。
    /// </summary>
    [Category("Appearance")]
    [DefaultValue(false)]
    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (_isOn == value)
            {
                return;
            }
            _isOn = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int diameter = Math.Min(Width, Height) - 4;
        if (diameter <= 2)
        {
            return;
        }

        int x = (Width - diameter) / 2;
        int y = (Height - diameter) / 2;
        var circleRect = new Rectangle(x, y, diameter, diameter);

        using var fillBrush = new SolidBrush(_isOn ? OnFillColor : OffFillColor);
        using var borderPen = new Pen(_isOn ? OnBorderColor : OffBorderColor, 1.5f);

        g.FillEllipse(fillBrush, circleRect);
        g.DrawEllipse(borderPen, circleRect);

        if (_isOn && diameter >= 10)
        {
            int highlightSize = Math.Max(4, diameter / 3);
            var highlightRect = new Rectangle(
                x + diameter / 5,
                y + diameter / 6,
                highlightSize,
                highlightSize);
            using var highlightBrush = new SolidBrush(OnHighlightColor);
            g.FillEllipse(highlightBrush, highlightRect);
        }
    }
}
