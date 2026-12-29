using System.Numerics;
using Duskherd.Client.Game;

namespace Duskherd.Tests;

internal static class Scene
{
    public const float Dt = 1f / 60;

    /// <summary>A run with no moths, bats or webs, and the flower out of the way.</summary>
    public static Engine Empty(int seed = 1)
    {
        var e = new Engine(seed);
        e.Moths.Clear();
        e.Bats.Clear();
        e.Webs.Clear();
        e.Flower = new(700, 700);
        return e;
    }

    public static Moth AddMoth(this Engine e, float x, float y)
    {
        var m = new Moth { Pos = new(x, y) };
        e.Moths.Add(m);
        return m;
    }

    public static Bat AddBat(this Engine e, float x, float y)
    {
        var b = new Bat { Pos = new(x, y) };
        e.Bats.Add(b);
        return b;
    }

    public static List<GameEvent> Run(this Engine e, float seconds, InputState input = default)
    {
        var events = new List<GameEvent>();
        for (int i = 0; i < (int)MathF.Round(seconds / Dt); i++)
        {
            e.Step(Dt, input);
            events.AddRange(e.Events);
        }
        return events;
    }

    public static InputState Move(float x, float y) => new(new(x, y), null, false, false);
    public static InputState To(float x, float y) => new(default, new Vector2(x, y), false, false);
    public static readonly InputState Flare = new(default, null, true, false);
    public static readonly InputState Shutter = new(default, null, false, true);
}
