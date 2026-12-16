using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace DivAcerManagerMax;

/// <summary>
///     Graph of temperature against fan speed with points that can be dragged or moved with the arrow keys
/// </summary>
public class FanCurveEditor : Control
{
    private const int MinTemp = 30;
    private const int MaxTemp = 100;
    private const int MinGap = 2; // °C between two points
    private const double GrabDistance = 28;

    public static readonly StyledProperty<IBrush> LineBrushProperty =
        AvaloniaProperty.Register<FanCurveEditor, IBrush>(nameof(LineBrush), Brushes.White);

    public static readonly StyledProperty<IBrush> TextBrushProperty =
        AvaloniaProperty.Register<FanCurveEditor, IBrush>(nameof(TextBrush), Brushes.White);

    public static readonly StyledProperty<IBrush> MutedBrushProperty =
        AvaloniaProperty.Register<FanCurveEditor, IBrush>(nameof(MutedBrush), Brushes.Gray);

    public static readonly StyledProperty<IBrush> GridBrushProperty =
        AvaloniaProperty.Register<FanCurveEditor, IBrush>(nameof(GridBrush), Brushes.DimGray);

    public static readonly StyledProperty<IBrush> BubbleBrushProperty =
        AvaloniaProperty.Register<FanCurveEditor, IBrush>(nameof(BubbleBrush), Brushes.Black);

    /// <summary>Temperature right now, marked on the curve. 0 hides the marker.</summary>
    public static readonly StyledProperty<double> CurrentTempProperty =
        AvaloniaProperty.Register<FanCurveEditor, double>(nameof(CurrentTemp));

    private bool _dragging;
    private bool _changed;
    private int _hovered = -1;
    private List<int[]> _points = [[40, 20], [90, 100]];
    private int _selected;

    static FanCurveEditor()
    {
        AffectsRender<FanCurveEditor>(LineBrushProperty, TextBrushProperty, MutedBrushProperty, GridBrushProperty,
            BubbleBrushProperty, CurrentTempProperty, IsFocusedProperty);
        FocusableProperty.OverrideDefaultValue<FanCurveEditor>(true);
    }

    public IBrush LineBrush
    {
        get => GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    public IBrush TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public IBrush MutedBrush
    {
        get => GetValue(MutedBrushProperty);
        set => SetValue(MutedBrushProperty, value);
    }

    public IBrush GridBrush
    {
        get => GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public IBrush BubbleBrush
    {
        get => GetValue(BubbleBrushProperty);
        set => SetValue(BubbleBrushProperty, value);
    }

    public double CurrentTemp
    {
        get => GetValue(CurrentTempProperty);
        set => SetValue(CurrentTempProperty, value);
    }

    /// <summary>Slowest speed at which the fans turn steadily</summary>
    public int MinSpeed { get; set; } = 20;

    /// <summary>From this temperature on the fans always run at full speed</summary>
    public int SafetyTemp { get; set; } = 95;

    public bool IsDragging => _dragging;

    /// <summary>[temperature, speed] pairs from left to right</summary>
    public List<int[]> Points
    {
        get => _points.Select(p => (int[])p.Clone()).ToList();
        set
        {
            _points = value.Select(p => (int[])p.Clone()).ToList();
            _selected = Math.Clamp(_selected, 0, _points.Count - 1);
            Describe();
            InvalidateVisual();
        }
    }

    /// <summary>Raised when a point was let go, not for every step on the way</summary>
    public event EventHandler? Edited;

    private Rect Plot => new(44, 14, Math.Max(1, Bounds.Width - 60), Math.Max(1, Bounds.Height - 46));

    private double X(double temp) => Plot.Left + Plot.Width * (temp - MinTemp) / (MaxTemp - MinTemp);

    private double Y(double speed) => Plot.Bottom - Plot.Height * speed / 100;

    private Point At(int[] point) => new(X(point[0]), Y(point[1]));

    private double SpeedAt(double temp)
    {
        if (temp <= _points[0][0]) return _points[0][1];
        for (var i = 1; i < _points.Count; i++)
        {
            var (a, b) = (_points[i - 1], _points[i]);
            if (temp <= b[0]) return a[1] + (b[1] - a[1]) * (temp - a[0]) / (b[0] - a[0]);
        }

        return _points[^1][1];
    }

    public override void Render(DrawingContext context)
    {
        var plot = Plot;
        // Makes the whole area react to the pointer
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        var grid = new Pen(GridBrush);
        for (var speed = 0; speed <= 100; speed += 25)
        {
            context.DrawLine(grid, new Point(plot.Left, Y(speed)), new Point(plot.Right, Y(speed)));
            var label = Text($"{speed}%", MutedBrush);
            context.DrawText(label, new Point(plot.Left - 8 - label.Width, Y(speed) - label.Height / 2));
        }

        for (var temp = MinTemp; temp <= MaxTemp; temp += 10)
        {
            context.DrawLine(grid, new Point(X(temp), plot.Top), new Point(X(temp), plot.Bottom));
            var label = Text($"{temp}°", MutedBrush);
            context.DrawText(label, new Point(X(temp) - label.Width / 2, plot.Bottom + 8));
        }

        // The curve, flat on both sides and at full speed from the safety temperature on
        var line = new StreamGeometry();
        var area = new StreamGeometry();
        using (var l = line.Open())
        using (var a = area.Open())
        {
            var safety = X(SafetyTemp);
            var path = new List<Point> { new(plot.Left, Y(_points[0][1])) };
            path.AddRange(_points.Where(p => p[0] < SafetyTemp).Select(At));
            path.Add(new Point(safety, Y(SpeedAt(SafetyTemp))));
            path.Add(new Point(safety, Y(100)));
            path.Add(new Point(plot.Right, Y(100)));
            l.BeginFigure(path[0], false);
            a.BeginFigure(plot.BottomLeft, true);
            foreach (var point in path)
            {
                l.LineTo(point);
                a.LineTo(point);
            }

            a.LineTo(plot.BottomRight);
            l.EndFigure(false);
            a.EndFigure(true);
        }

        using (context.PushOpacity(0.12))
        {
            context.DrawGeometry(LineBrush, null, area);
        }

        context.DrawGeometry(null, new Pen(LineBrush, 2.5, lineJoin: PenLineJoin.Round), line);

        if (CurrentTemp > 0)
        {
            var temp = Math.Clamp(CurrentTemp, MinTemp, MaxTemp);
            var speed = temp >= SafetyTemp ? 100 : SpeedAt(temp);
            context.DrawLine(new Pen(TextBrush, 1, DashStyle.Dash), new Point(X(temp), plot.Top),
                new Point(X(temp), plot.Bottom));
            context.DrawEllipse(TextBrush, null, new Point(X(temp), Y(speed)), 4, 4);
            var label = Text($"Now {CurrentTemp:0}°C", TextBrush);
            var left = X(temp) + 8 + label.Width > plot.Right ? X(temp) - 8 - label.Width : X(temp) + 8;
            context.DrawText(label, new Point(left, plot.Bottom - label.Height - 4));
        }

        var active = _dragging || IsFocused ? _selected : _hovered;
        for (var i = 0; i < _points.Count; i++)
        {
            var radius = i == active ? 9 : 7;
            context.DrawEllipse(BubbleBrush, new Pen(LineBrush, 2.5), At(_points[i]), radius, radius);
            if (i == active) context.DrawEllipse(LineBrush, null, At(_points[i]), 4, 4);
        }

        if (active < 0) return;
        var bubble = Text($"{_points[active][0]}°C   {_points[active][1]}%", TextBrush);
        var size = new Size(bubble.Width + 20, bubble.Height + 10);
        var at = At(_points[active]);
        var top = at.Y - size.Height - 16;
        if (top < 0) top = at.Y + 16;
        var box = new Rect(new Point(Math.Clamp(at.X - size.Width / 2, 0, Math.Max(0, Bounds.Width - size.Width)), top),
            size);
        context.DrawRectangle(BubbleBrush, new Pen(GridBrush), box, 6, 6);
        context.DrawText(bubble, box.TopLeft + new Point(10, 5));
    }

    private FormattedText Text(string text, IBrush brush)
    {
        return new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(GetValue(TextBlock.FontFamilyProperty)), 12, brush);
    }

    private int PointNear(Point position)
    {
        var nearest = Enumerable.Range(0, _points.Count)
            .MinBy(i => Point.Distance(At(_points[i]), position));
        return Point.Distance(At(_points[nearest]), position) <= GrabDistance ? nearest : -1;
    }

    /// <summary>Move a point between its neighbours; the others give way so the curve never falls</summary>
    private void MoveSelected(int temp, int speed)
    {
        var low = _selected == 0 ? MinTemp : _points[_selected - 1][0] + MinGap;
        var high = _selected == _points.Count - 1 ? SafetyTemp : _points[_selected + 1][0] - MinGap;
        temp = Math.Clamp(temp, low, Math.Max(low, high));
        speed = Math.Clamp(speed, MinSpeed, 100);
        if (_points[_selected][0] == temp && _points[_selected][1] == speed) return;

        _points[_selected] = [temp, speed];
        for (var i = 0; i < _points.Count; i++)
            _points[i][1] = i < _selected ? Math.Min(_points[i][1], speed) : Math.Max(_points[i][1], speed);
        _changed = true;
        Describe();
        InvalidateVisual();
    }

    private void Describe()
    {
        AutomationProperties.SetHelpText(this,
            $"Point {_selected + 1} of {_points.Count}: {_points[_selected][0]} °C, {_points[_selected][1]}%");
    }

    private void Finish()
    {
        if (!_changed) return;
        _changed = false;
        Edited?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var near = PointNear(e.GetPosition(this));
        if (near < 0) return;
        _selected = near;
        _dragging = true;
        e.Pointer.Capture(this);
        e.Handled = true;
        Focus();
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var position = e.GetPosition(this);
        if (_dragging)
        {
            MoveSelected((int)Math.Round(MinTemp + (position.X - Plot.Left) / Plot.Width * (MaxTemp - MinTemp)),
                (int)Math.Round((Plot.Bottom - position.Y) / Plot.Height * 100));
            return;
        }

        var hovered = PointNear(position);
        if (hovered == _hovered) return;
        _hovered = hovered;
        Cursor = hovered < 0 ? null : new Cursor(StandardCursorType.Hand);
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hovered = -1;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragging) e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragging = false;
        InvalidateVisual();
        Finish();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var point = _points[_selected];
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        switch (e.Key)
        {
            case Key.Left when shift: MoveSelected(point[0] - 1, point[1]); break;
            case Key.Right when shift: MoveSelected(point[0] + 1, point[1]); break;
            case Key.Left: _selected = Math.Max(0, _selected - 1); break;
            case Key.Right: _selected = Math.Min(_points.Count - 1, _selected + 1); break;
            case Key.Up: MoveSelected(point[0], point[1] + 1); break;
            case Key.Down: MoveSelected(point[0], point[1] - 1); break;
            default: return;
        }

        e.Handled = true;
        Describe();
        InvalidateVisual();
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        Finish();
    }
}
