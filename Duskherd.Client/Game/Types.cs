using System.Numerics;

namespace Duskherd.Client.Game;

public readonly record struct InputState(
    Vector2 Move,      // keyboard direction, each axis -1..1; engine normalizes if length > 1
    Vector2? Target,   // held pointer in world units; used only when Move is zero
    bool Flare,        // true only on the step the button was pressed
    bool Shutter);     // true while held

public sealed class Moth
{
    public Vector2 Pos;
    public Vector2 Vel;
    public bool Lit;       // following the lantern this step
    public bool Webbed;
    public float Immune;   // seconds of web immunity left
}

public sealed class Bat
{
    public Vector2 Pos;
    public Vector2 Vel;
    public float Flee;     // seconds left fleeing
    public float Rest;     // seconds left resting after a meal
}

public readonly record struct Web(Vector2 Pos, float Radius);

public enum GameEventType { Delivered, Eaten, Webbed, Freed, Flared, FlowerMoved, NightStarted, GameOver }

// Amount: Delivered = points; NightStarted = night; otherwise 0.
public readonly record struct GameEvent(GameEventType Type, Vector2 Pos, int Amount);
