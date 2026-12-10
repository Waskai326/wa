using System.Drawing.Drawing2D;
using Fx3uMonitor.Station3;

namespace Fx3uMonitor.Controls;

/// <summary>
/// 夏天藍天白雲風格之機電整合丙級第三題題庫流程圖繪製畫布。
/// </summary>
public sealed class FlowchartCanvas : UserControl
{
    private FlowchartModeTab _displayMode = FlowchartModeTab.Single;
    private string? _activeStepId;
    private bool _isActiveMode;
    private bool _isEmergencyStopped;

    public FlowchartCanvas()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint,
            true);

        AutoScroll = true;
        AutoScrollMinSize = new Size(760, 760);
    }

    public void UpdateState(
        FlowchartModeTab displayMode,
        string? activeStepId,
        bool isActiveMode,
        bool isEmergencyStopped)
    {
        if (_displayMode == displayMode
            && _activeStepId == activeStepId
            && _isActiveMode == isActiveMode
            && _isEmergencyStopped == isEmergencyStopped)
        {
            return;
        }

        _displayMode = displayMode;
        _activeStepId = activeStepId;
        _isActiveMode = isActiveMode;
        _isEmergencyStopped = isEmergencyStopped;

        AutoScrollMinSize = _displayMode switch
        {
            FlowchartModeTab.Single => new Size(780, 920),
            FlowchartModeTab.Continuous => new Size(780, 780),
            _ => new Size(760, 640)
        };

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        DrawSummerSkyBackground(g, ClientRectangle);

        g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
        int canvasWidth = Math.Max(ClientSize.Width, AutoScrollMinSize.Width);

        switch (_displayMode)
        {
            case FlowchartModeTab.Homing:
                DrawLinearFlowchart(g, canvasWidth, Station3FlowchartCatalog.HomingSteps);
                break;
            case FlowchartModeTab.Single:
                DrawSingleCycleFlowchart(g, canvasWidth);
                break;
            case FlowchartModeTab.Continuous:
                DrawContinuousCycleFlowchart(g, canvasWidth);
                break;
            case FlowchartModeTab.StepTune:
                DrawLinearFlowchart(g, canvasWidth, Station3FlowchartCatalog.StepTuneSteps);
                break;
        }
    }

    private static void DrawSummerSkyBackground(Graphics g, Rectangle bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        using var skyBrush = new LinearGradientBrush(
            bounds,
            Color.FromArgb(125, 206, 250),
            Color.FromArgb(240, 249, 255),
            LinearGradientMode.Vertical);
        g.FillRectangle(skyBrush, bounds);

        // 柔和白雲裝飾
        DrawCloud(g, bounds.Width - 210, 18, 1.05f, 150);
        DrawCloud(g, 24, 34, 0.9f, 135);
        DrawCloud(g, bounds.Width / 2 - 90, bounds.Height - 105, 1.15f, 110);
    }

    private static void DrawCloud(Graphics g, int x, int y, float scale, int alpha)
    {
        using var cloudBrush = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255));
        g.FillEllipse(cloudBrush, x, y + 18 * scale, 110 * scale, 38 * scale);
        g.FillEllipse(cloudBrush, x + 20 * scale, y + 4 * scale, 56 * scale, 46 * scale);
        g.FillEllipse(cloudBrush, x + 54 * scale, y + 10 * scale, 48 * scale, 40 * scale);
    }

    private void DrawLinearFlowchart(
        Graphics g,
        int canvasWidth,
        IReadOnlyList<FlowchartStepDefinition> steps)
    {
        int centerX = canvasWidth / 2;
        int nodeWidth = 430;
        int nodeHeight = 68;
        int gap = 26;
        int y = 26;

        for (int i = 0; i < steps.Count; i++)
        {
            var rect = new Rectangle(centerX - nodeWidth / 2, y, nodeWidth, nodeHeight);
            DrawNode(g, steps[i], rect);

            if (i < steps.Count - 1)
            {
                DrawArrow(g, new Point(centerX, rect.Bottom), new Point(centerX, rect.Bottom + gap));
            }

            y += nodeHeight + gap;
        }
    }

    private void DrawSingleCycleFlowchart(Graphics g, int canvasWidth)
    {
        IReadOnlyList<FlowchartStepDefinition> steps = Station3FlowchartCatalog.SingleSteps;
        int centerX = canvasWidth / 2;
        int nodeWidth = 420;
        int nodeHeight = 62;
        int gap = 24;
        int y = 24;

        // S0, S1, S2
        for (int i = 0; i <= 2; i++)
        {
            var rect = new Rectangle(centerX - nodeWidth / 2, y, nodeWidth, nodeHeight);
            DrawNode(g, steps[i], rect);
            DrawArrow(g, new Point(centerX, rect.Bottom), new Point(centerX, rect.Bottom + gap));
            y += nodeHeight + gap;
        }

        // S3 決策菱形
        int diamondWidth = 300;
        int diamondHeight = 76;
        var s3Rect = new Rectangle(centerX - diamondWidth / 2, y, diamondWidth, diamondHeight);
        DrawNode(g, steps[3], s3Rect);

        // S4_L 與 S4_R 分支
        int branchY = s3Rect.Bottom + 36;
        int branchWidth = 280;
        int branchHeight = 66;
        int branchOffset = 175;
        var leftRect = new Rectangle(centerX - branchOffset - branchWidth / 2, branchY, branchWidth, branchHeight);
        var rightRect = new Rectangle(centerX + branchOffset - branchWidth / 2, branchY, branchWidth, branchHeight);

        DrawBranchArrow(g, new Point(s3Rect.Left, s3Rect.Top + diamondHeight / 2), new Point(leftRect.Left + branchWidth / 2, leftRect.Top), "左側 (X10=ON)", isLeft: true);
        DrawBranchArrow(g, new Point(s3Rect.Right, s3Rect.Top + diamondHeight / 2), new Point(rightRect.Left + branchWidth / 2, rightRect.Top), "右側 (X10=OFF)", isLeft: false);

        DrawNode(g, steps[4], leftRect);
        DrawNode(g, steps[5], rightRect);

        // 匯流至 S5
        int mergeY = leftRect.Bottom + 32;
        DrawMergeArrow(g, new Point(leftRect.Left + branchWidth / 2, leftRect.Bottom), new Point(centerX, mergeY));
        DrawMergeArrow(g, new Point(rightRect.Left + branchWidth / 2, rightRect.Bottom), new Point(centerX, mergeY));

        y = mergeY;
        for (int i = 6; i < steps.Count; i++)
        {
            var rect = new Rectangle(centerX - nodeWidth / 2, y, nodeWidth, nodeHeight);
            DrawNode(g, steps[i], rect);
            if (i < steps.Count - 1)
            {
                DrawArrow(g, new Point(centerX, rect.Bottom), new Point(centerX, rect.Bottom + gap));
            }
            y += nodeHeight + gap;
        }
    }

    private void DrawContinuousCycleFlowchart(Graphics g, int canvasWidth)
    {
        IReadOnlyList<FlowchartStepDefinition> steps = Station3FlowchartCatalog.ContinuousSteps;
        int centerX = canvasWidth / 2 + 25;
        int nodeWidth = 410;
        int nodeHeight = 62;
        int gap = 22;
        int y = 24;

        Rectangle c2Rect = Rectangle.Empty;

        for (int i = 0; i < 6; i++)
        {
            var rect = new Rectangle(centerX - nodeWidth / 2, y, nodeWidth, nodeHeight);
            if (i == 2)
            {
                c2Rect = rect;
            }
            DrawNode(g, steps[i], rect);
            DrawArrow(g, new Point(centerX, rect.Bottom), new Point(centerX, rect.Bottom + gap));
            y += nodeHeight + gap;
        }

        // C6 決策菱形
        int diamondWidth = 290;
        int diamondHeight = 76;
        var c6Rect = new Rectangle(centerX - diamondWidth / 2, y, diamondWidth, diamondHeight);
        DrawNode(g, steps[6], c6Rect);

        // 回圈箭頭（未滿 4 件回到 C2）
        int loopX = c2Rect.Left - 56;
        using var loopPen = new Pen(Color.FromArgb(2, 132, 199), 2.2f);
        loopPen.CustomEndCap = new AdjustableArrowCap(5, 6);
        Point[] loopPoints =
        {
            new(c6Rect.Left, c6Rect.Top + diamondHeight / 2),
            new(loopX, c6Rect.Top + diamondHeight / 2),
            new(loopX, c2Rect.Top + nodeHeight / 2),
            new(c2Rect.Left, c2Rect.Top + nodeHeight / 2)
        };
        g.DrawLines(loopPen, loopPoints);

        using var labelFont = new Font("Microsoft JhengHei UI", 8.5f, FontStyle.Bold);
        using var labelBrush = new SolidBrush(Color.FromArgb(3, 105, 161));
        g.DrawString("否 (<4 件)", labelFont, labelBrush, loopX - 18, (c6Rect.Top + c2Rect.Top) / 2);

        // 向下至 C7
        int c7Y = c6Rect.Bottom + 30;
        DrawArrow(g, new Point(centerX, c6Rect.Bottom), new Point(centerX, c7Y));
        g.DrawString("是 (滿 4 件)", labelFont, labelBrush, centerX + 10, c6Rect.Bottom + 6);

        var c7Rect = new Rectangle(centerX - nodeWidth / 2, c7Y, nodeWidth, nodeHeight);
        DrawNode(g, steps[7], c7Rect);
    }

    private void DrawNode(Graphics g, FlowchartStepDefinition step, Rectangle rect)
    {
        bool isActive = _isActiveMode && string.Equals(_activeStepId, step.Id, StringComparison.Ordinal);

        if (isActive)
        {
            Color glowColor = _isEmergencyStopped
                ? Color.FromArgb(95, 220, 38, 38)
                : Color.FromArgb(110, 251, 191, 36);
            var glowRect = Rectangle.Inflate(rect, 6, 6);
            using var glowPath = CreateShapePath(step.Shape, glowRect);
            using var glowBrush = new SolidBrush(glowColor);
            g.FillPath(glowBrush, glowPath);
        }
        else
        {
            var shadowRect = new Rectangle(rect.X + 2, rect.Y + 3, rect.Width, rect.Height);
            using var shadowPath = CreateShapePath(step.Shape, shadowRect);
            using var shadowBrush = new SolidBrush(Color.FromArgb(28, 14, 116, 144));
            g.FillPath(shadowBrush, shadowPath);
        }

        Color fillColor = isActive
            ? (_isEmergencyStopped ? Color.FromArgb(254, 226, 226) : Color.FromArgb(255, 248, 214))
            : Color.FromArgb(252, 255, 255, 255);
        Color borderColor = isActive
            ? (_isEmergencyStopped ? Color.Firebrick : Color.FromArgb(245, 158, 11))
            : Color.FromArgb(56, 189, 248);
        float borderWidth = isActive ? 3f : 1.7f;

        using var path = CreateShapePath(step.Shape, rect);
        using var fillBrush = new SolidBrush(fillColor);
        using var borderPen = new Pen(borderColor, borderWidth);
        g.FillPath(fillBrush, path);
        g.DrawPath(borderPen, path);

        // 文字
        Rectangle textRect = step.Shape == FlowchartNodeShape.Decision
            ? Rectangle.Inflate(rect, -34, -10)
            : Rectangle.Inflate(rect, -16, -8);

        using var titleFont = new Font("Microsoft JhengHei UI", 9.75f, FontStyle.Bold);
        using var subFont = new Font("Microsoft JhengHei UI", 8.25f, FontStyle.Regular);
        using var titleBrush = new SolidBrush(Color.FromArgb(15, 23, 42));
        using var subBrush = new SolidBrush(Color.FromArgb(51, 65, 85));
        using var centerFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        var titleRect = new Rectangle(textRect.X, textRect.Y, textRect.Width, textRect.Height / 2 + 2);
        var subRect = new Rectangle(textRect.X, textRect.Y + textRect.Height / 2 - 2, textRect.Width, textRect.Height / 2 + 2);
        g.DrawString(step.Title, titleFont, titleBrush, titleRect, centerFormat);
        g.DrawString(step.Subtitle, subFont, subBrush, subRect, centerFormat);

        // # 調機暫停標記
        if (step.HasTunePauseMarker)
        {
            var badgeRect = new Rectangle(rect.X - 10, rect.Y + 6, 24, 22);
            using var badgePath = CreateRoundedRect(badgeRect, 6);
            using var badgeBrush = new SolidBrush(Color.FromArgb(249, 115, 22));
            using var badgeFont = new Font("Microsoft JhengHei UI", 9f, FontStyle.Bold);
            g.FillPath(badgeBrush, badgePath);
            g.DrawString("#", badgeFont, Brushes.White, badgeRect, centerFormat);
        }

        // 目前步驟標籤
        if (isActive)
        {
            var activeRect = new Rectangle(rect.Right - 84, rect.Y - 10, 82, 20);
            using var activePath = CreateRoundedRect(activeRect, 10);
            using var activeBrush = new SolidBrush(_isEmergencyStopped ? Color.Firebrick : Color.FromArgb(2, 132, 199));
            using var activeFont = new Font("Microsoft JhengHei UI", 7.75f, FontStyle.Bold);
            g.FillPath(activeBrush, activePath);
            g.DrawString(_isEmergencyStopped ? "■ 急停中" : "▶ 目前步驟", activeFont, Brushes.White, activeRect, centerFormat);
        }
    }

    private static GraphicsPath CreateShapePath(FlowchartNodeShape shape, Rectangle rect)
    {
        return shape switch
        {
            FlowchartNodeShape.Terminal => CreateRoundedRect(rect, rect.Height / 2),
            FlowchartNodeShape.Decision => CreateDiamond(rect),
            _ => CreateRoundedRect(rect, 12)
        };
    }

    private static GraphicsPath CreateDiamond(Rectangle rect)
    {
        var path = new GraphicsPath();
        Point[] points =
        {
            new(rect.X + rect.Width / 2, rect.Top),
            new(rect.Right, rect.Y + rect.Height / 2),
            new(rect.X + rect.Width / 2, rect.Bottom),
            new(rect.Left, rect.Y + rect.Height / 2)
        };
        path.AddPolygon(points);
        return path;
    }

    private static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
    {
        int d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void DrawArrow(Graphics g, Point from, Point to)
    {
        using var pen = new Pen(Color.FromArgb(2, 132, 199), 2.2f);
        pen.CustomEndCap = new AdjustableArrowCap(5, 6);
        g.DrawLine(pen, from, to);
    }

    private static void DrawBranchArrow(Graphics g, Point from, Point to, string label, bool isLeft)
    {
        using var pen = new Pen(Color.FromArgb(2, 132, 199), 2.2f);
        pen.CustomEndCap = new AdjustableArrowCap(5, 6);
        var corner = new Point(to.X, from.Y);
        g.DrawLines(pen, new[] { from, corner, to });

        using var font = new Font("Microsoft JhengHei UI", 8.25f, FontStyle.Bold);
        using var brush = new SolidBrush(Color.FromArgb(3, 105, 161));
        int labelX = isLeft ? to.X + 8 : corner.X - 96;
        g.DrawString(label, font, brush, labelX, from.Y - 18);
    }

    private static void DrawMergeArrow(Graphics g, Point from, Point to)
    {
        using var pen = new Pen(Color.FromArgb(2, 132, 199), 2.2f);
        pen.CustomEndCap = new AdjustableArrowCap(5, 6);
        int midY = from.Y + (to.Y - from.Y) / 2;
        g.DrawLines(pen, new[] { from, new Point(from.X, midY), new Point(to.X, midY), to });
    }
}
