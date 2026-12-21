namespace Mimistrap.Loaders;

/// <summary>
/// Where the blimp and the bar below it are. Both come out of the same step, so they can't drift apart.
/// Positions are fractions of the bar's width. Pure numbers, nothing is drawn here.
/// </summary>
public sealed class SkyFlight
{
    /// <summary>Length of the moving part of an endless bar.</summary>
    public const double Segment = 0.28;
    /// <summary>Seconds to fly there and back.</summary>
    public const double Period = 5.2;
    private const double Switch = 0.8, Turning = 1.15; // seconds

    private double _time = Period / 4, _shown, _rate, _exit, _exitSpeed, _speed, _turn = 1;
    private double _mix; // 0 = endless, 1 = real progress

    /// <summary>0..1, or null for an endless bar.</summary>
    public double? Progress { get; set; }

    /// <summary>Edges of the white part of the bar.</summary>
    public double Left { get; private set; }
    public double Right { get; private set; }
    /// <summary>Middle of the blimp.</summary>
    public double Place { get; private set; }
    /// <summary>1 = nose to the right, -1 = to the left, in between while it turns round.</summary>
    public double Facing => Math.Sin(_turn * Math.PI / 2);
    /// <summary>How hard the blimp works, 0..1. Follows its speed.</summary>
    public double Power { get; private set; }
    /// <summary>Speed of the clouds, 1 = normal.</summary>
    public double Wind { get; private set; } = 1;

    public SkyFlight() => Settle();

    /// <summary>Middle of the moving part of an endless bar.</summary>
    public static double Swing(double seconds) => 0.5 - (1 - Segment) / 2 * Math.Cos(2 * Math.PI * seconds / Period);

    /// <summary>Goes straight to where everything belongs, without movement.</summary>
    public void Settle()
    {
        _mix = Progress is null ? 0 : 1;
        _shown = Clean(Progress ?? 0);
        _rate = _exit = _exitSpeed = _speed = Power = 0;
        _time = Period / 4; // the middle, on the way to the right
        _turn = 1;
        Put();
    }

    public void Step(double dt)
    {
        if (dt <= 0) return;
        double before = Place;
        if (Progress is { } p)
        {
            if (_mix == 0) (_shown, _rate) = (Clean(p), 0);
            Glide(ref _shown, ref _rate, Clean(p), 0.45, dt);
            _shown = Clean(_shown);
        }
        // the endless bar picks up from where the blimp is
        else if (_mix == 1) _time = Math.Acos(Math.Clamp((0.5 - Place) / ((1 - Segment) / 2), -1, 1)) * Period / (2 * Math.PI);
        _time = (_time + dt) % Period;
        _mix = Math.Clamp(_mix + (Progress is null ? -dt : dt) / Switch, 0, 1);

        if (Progress >= 1 && _shown > 0.985)
        {
            _exitSpeed += 1.6 * dt;
            _exit = Math.Min(1.2, _exit + _exitSpeed * dt);
        }
        else if (_exit != 0)
        {
            if (_exit > 0.55) // already out of sight on the right, so it comes back in from the left
            {
                (_exit, _exitSpeed) = (_exit - Place - 0.35, 0);
                before = -0.35;
            }
            Glide(ref _exit, ref _exitSpeed, 0, 0.5, dt);
            if (Math.Abs(_exit) < 0.0005) _exit = _exitSpeed = 0;
        }
        Put();

        double speed = (Place - before) / dt, ahead = speed + (speed - _speed) / dt * Turning / 2; // starts turning just before the end
        _speed = speed;
        double face = ahead > 0.02 ? 1 : ahead < -0.02 ? -1 : Progress is null ? Math.Sign(_turn) : 1;
        double by = 2 * dt / Turning;
        _turn += Math.Clamp(face - _turn, -by, by);
        Power += (Math.Abs(speed) / (Math.Abs(speed) + 0.08) - Power) * (1 - Math.Exp(-dt / 0.35));
        double mix = Smooth(_mix);
        Wind = (1 - mix) + mix * (0.35 + 8 * Power);
    }

    private void Put()
    {
        double mix = Smooth(_mix), swing = Swing(_time);
        Left = (1 - mix) * (swing - Segment / 2);
        Right = (1 - mix) * (swing + Segment / 2) + mix * _shown;
        Place = (1 - mix) * swing + mix * (Segment / 2 + _shown * (1 - Segment)) + _exit;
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
