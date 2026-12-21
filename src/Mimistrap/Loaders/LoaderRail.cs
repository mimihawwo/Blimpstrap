using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mimistrap.Loaders;

/// <summary>A single clipped fill for both byte progress and the moving segment.</summary>
internal sealed class LoaderRail : Grid
{
    // Fractions of the track keep the same cadence on the compact dialogs.
    private const double Segment = 128.0 / 460;
    private const double Speed = 192.0 / 460;
    private const double Transition = 0.18;

    private readonly RectangleGeometry _clip = new();
    private readonly Stopwatch _clock = new();
    private double? _value;
    private double _left, _right, _startLeft, _startRight;
    private bool _driven;

    public LoaderRail()
    {
        ClipToBounds = true;
        Loaded += (_, _) =>
        {
            UpdateFill();
            if (_value is null && !_driven) Start();
        };
        Unloaded += (_, _) => Stop();
        SizeChanged += (_, _) => UpdateFill();
    }

    public void SetLayers(FrameworkElement track, FrameworkElement fill)
    {
        fill.Clip = _clip;
        Children.Add(track);
        Children.Add(fill);
    }

    public void SetProgress(double? value)
    {
        value = value is double n ? Math.Clamp(n, 0, 1) : null;
        if (_value == value) return;

        bool switchMode = value.HasValue != _value.HasValue;
        _value = value;
        if (!IsLoaded || !SystemParameters.ClientAreaAnimation)
        {
            Stop();
            UpdateFill();
        }
        else if (switchMode)
        {
            // Resume at the visible edges, including when a segment straddles the end.
            _startLeft = _left;
            _startRight = _right;
            Start();
        }
        else if (!_clock.IsRunning) UpdateFill();
    }

    /// <summary>For a scene with its own clock, which then has to call this for every change.</summary>
    public void Drive(double left, double right)
    {
        _driven = true;
        (_left, _right) = (left, right);
        _clip.RadiusX = _clip.RadiusY = ActualHeight / 2;
        _clip.Rect = new Rect(left * ActualWidth, 0, Math.Max(0, right - left) * ActualWidth, ActualHeight);
    }

    private void Start()
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        if (!_clock.IsRunning) CompositionTarget.Rendering += RenderFrame;
        _clock.Restart();
    }

    public void Stop()
    {
        if (!_clock.IsRunning) return;
        CompositionTarget.Rendering -= RenderFrame;
        _clock.Reset();
    }

    private void RenderFrame(object? sender, EventArgs e) => UpdateFill();

    private void UpdateFill()
    {
        if (_driven) { Drive(_left, _right); return; }
        double seconds = _clock.Elapsed.TotalSeconds;
        double t = _clock.IsRunning ? Math.Min(1, seconds / Transition) : 1;
        if (_value is double target)
        {
            _left = _startLeft * (1 - t);
            _right = _startRight + (target - _startRight) * t;
            if (t == 1) Stop();
        }
        else if (SystemParameters.ClientAreaAnimation)
        {
            // Let the leading edge keep travelling while the trailing edge catches up.
            double end = (_startRight + seconds * Speed) % (1 + Segment);
            _left = Math.Max(0, _startLeft + (end - Segment - _startLeft) * t);
            _right = Math.Min(1, end);
        }
        else
        {
            Stop();
            _left = (1 - Segment) / 2;
            _right = _left + Segment;
        }

        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double x = Math.Round(_left * ActualWidth * scale) / scale;
        double endX = Math.Round(_right * ActualWidth * scale) / scale;
        _clip.Rect = new Rect(x, 0, endX - x, ActualHeight);
    }
}
