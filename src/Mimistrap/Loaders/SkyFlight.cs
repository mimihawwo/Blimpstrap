namespace Mimistrap.Loaders;

/// <summary>
/// Where the blimp and the bar below it are. Both only ever go forwards. With real progress the blimp flies along with the bar.
/// While there is nothing to measure, and once the bar is full, it flies in a circle: to the right in front, back to the left further away.
/// Positions are fractions of the bar's width. Pure numbers, nothing is drawn here.
/// </summary>
public sealed class SkyFlight
{
    /// <summary>Length of the moving part of an endless bar.</summary>
    public const double Segment = 0.28;
    /// <summary>Seconds for one circle, and for the moving part of the bar to cross.</summary>
    public const double Period = 4.4;
    private const double Reach = (1 - Segment) / 2; // half the way between both ends
    private const double Blend = 0.8, Patience = 0.35, Drain = 2.6;
    private enum Bar { Endless, Draining, Filling }

    private Bar _bar = Bar.Endless;
    private double _across = 0.5;       // how far the endless part is on its way
    private double _goal, _shown, _rate; // real progress: what was reported, and what the bar shows
    private double _circle, _circling = 1, _pace = 1, _from = 0.5; // the angle, how much the circle counts, its speed, where it began
    private bool _round = true;
    private double _silent = 1;

    /// <summary>0..1, or null while there is nothing to measure.</summary>
    public double? Progress { get; set; }

    /// <summary>Edges of the white part of the bar.</summary>
    public double Left { get; private set; }
    public double Right { get; private set; }
    /// <summary>Middle of the blimp.</summary>
    public double Place { get; private set; }
    /// <summary>How far away the blimp is: 0 = right above the bar, 1 = at the back of its circle.</summary>
    public double Far { get; private set; }
    /// <summary>Where the nose points, as an angle seen from above: 0 = right, a quarter turn = to the viewer, minus a quarter = away.</summary>
    public double Heading { get; private set; }
    /// <summary>How hard the blimp works, 0..1. Follows its speed.</summary>
    public double Power { get; private set; }
    /// <summary>Speed of the clouds, 1 = normal.</summary>
    public double Wind { get; private set; } = 1;

    public SkyFlight() => Settle();

    private double Track => Segment / 2 + _shown * (1 - Segment);
    private double Orbit => 0.5 + Reach * Math.Sin(_circle);

    /// <summary>Goes straight to where everything belongs, without movement.</summary>
    public void Settle()
    {
        _round = Progress is null;
        _goal = _shown = Clean(Progress ?? 0);
        _bar = _round ? Bar.Endless : Bar.Filling;
        (_across, _circle, _circling, _pace, _from, _silent) = (0.5, 0, _round ? 1 : 0, 1, 0.5, _round ? 1 : 0);
        _rate = Power = 0;
        Put();
    }

    public void Step(double dt)
    {
        if (dt <= 0) return;
        _silent = Progress is null ? _silent + dt : 0;
        bool idle = _silent > Patience; // a short gap between two steps of the work is nothing to react to
        if (Progress is { } p)
        {
            p = Clean(p);
            if (_bar == Bar.Endless || _bar == Bar.Filling && p < _goal - 0.05) Restart(); // something new began, so the old bar moves out first
            _goal = _bar == Bar.Draining ? p : Math.Max(_goal, p);
        }
        else if (idle && _bar == Bar.Filling && _goal < 1) Restart();

        MoveBar(dt, idle);
        bool wantsCircle = idle || _bar != Bar.Filling || _goal >= 1 && _shown > 0.985;
        MoveBlimp(dt, wantsCircle, idle);
        Put();
    }

    private void Restart()
    {
        BeginCircle();
        _bar = Bar.Draining;
        _goal = _shown = _rate = 0;
    }

    private void MoveBar(double dt, bool idle)
    {
        switch (_bar)
        {
            case Bar.Endless:
                _across = (_across + dt / Period) % 1;
                (Left, Right) = (_across * (1 + Segment) - Segment, _across * (1 + Segment));
                break;
            case Bar.Draining:
                (Left, Right) = (Left + Drain * dt, Math.Max(Right, Left + Drain * dt));
                if (Left < 1) break;
                (_bar, _across) = (idle ? Bar.Endless : Bar.Filling, 0);
                (Left, Right) = idle ? (-Segment, 0) : (0, 0);
                break;
            case Bar.Filling:
                Glide(ref _shown, ref _rate, _goal, 0.45, dt);
                _shown = Clean(_shown);
                (Left, Right) = (0, _shown);
                break;
        }
    }

    private void BeginCircle()
    {
        if (_round) return;
        _round = true;
        _from = Place;
        _circle = Math.Asin(Math.Clamp((Place - 0.5) / Reach, -1, 1)); // the point of the circle where the blimp is
        _pace = 0;
    }

    private void MoveBlimp(double dt, bool wantsCircle, bool idle)
    {
        if (wantsCircle) BeginCircle();
        double end = Math.Asin(Math.Clamp((Track - 0.5) / Reach, -1, 1));
        // back to the bar only from its left end, on the way to the right, so it never has to fly backwards
        if (_round && !wantsCircle && _circling == 1 && Math.Abs(_circle) <= Math.PI / 2 && Orbit <= Track + 0.02) _round = false;

        double hurry = !idle && _goal < 1 ? 1.9 : 1; // the bar is already moving, so it doesn't take its time
        _pace += (hurry - _pace) * (1 - Math.Exp(-dt / 0.3));
        _circle += _pace * dt * 2 * Math.PI / Period;
        if (_round) { if (_circle > Math.PI) _circle -= 2 * Math.PI; }
        else _circle = Math.Min(_circle, end);
        _circling = Math.Clamp(_circling + (_round ? dt : -dt) / Blend, 0, 1);

        double c = Smooth(_circling);
        double speed = c * _pace * Reach * 2 * Math.PI / Period + (1 - c) * Math.Abs(_rate) * (1 - Segment);
        Power += (speed / (speed + 0.08) - Power) * (1 - Math.Exp(-dt / 0.35));
        Wind = c + (1 - c) * (0.35 + 8 * Power);
    }

    private void Put()
    {
        double c = Smooth(_circling);
        Place = (1 - c) * (_round ? _from : Track) + c * Orbit;
        Far = c * (1 - Math.Cos(_circle)) / 2;
        Heading = -c * _circle;
        if (_bar == Bar.Endless) (Left, Right) = (_across * (1 + Segment) - Segment, _across * (1 + Segment));
        else if (_bar == Bar.Filling) (Left, Right) = (0, _shown);
    }

    private static double Clean(double v) => double.IsNaN(v) ? 0 : Math.Clamp(v, 0, 1);
    public static double Smooth(double t) => t * t * (3 - 2 * t);

    /// <summary>Moves towards a goal and slows down in time, like a spring that never bounces. The same at every frame rate.</summary>
    private static void Glide(ref double value, ref double speed, double goal, double seconds, double dt)
    {
        double w = 2 / seconds, left = value - goal, push = (speed + w * left) * dt, fade = Math.Exp(-w * dt);
        value = goal + (left + push) * fade;
        speed = (speed - w * push) * fade;
    }
}
