# Architecture and Contract

Blazor WASM (.NET 10), client-only, like [Iron Crypt](../../../iron-crypt). No asset files, no new libraries, no audio. Rules: [[Design/Core Loop]].

## Layout and owners

| Path | Owner |
|---|---|
| `Duskherd.Client/Game/` | engine |
| `Duskherd.Client/` everything else (`Pages/Game.razor`, `wwwroot/`, csproj, Dockerfile, `nginx.conf`) | frontend |
| `Duskherd.Tests/` (xunit, references the client) | tester |

Namespaces: `Duskherd.Client.Game` (engine), `Duskherd.Client.Pages` (UI), `Duskherd.Tests`. Copy csproj, Dockerfile, nginx.conf and index.html patterns from Iron Crypt.

## Engine API (`Duskherd.Client.Game`)

`Game/` is headless: no `IJSRuntime`, no DOM, no Blazor, no clock. Randomness only from the seed. Uses `System.Numerics.Vector2`.

```csharp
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

public sealed class Engine
{
    public const float Size = 800, LightRadius = 140, FlareRadius = 300,
                       FlowerRadius = 50, MaxOil = 100;

    public Engine(int seed);                        // a new run, ready to step
    public void Step(float dt, in InputState input); // dt seconds, caller keeps it <= 0.05; no-op when IsOver

    public Vector2 Lantern { get; set; }
    public Vector2 Flower { get; set; }
    public List<Moth> Moths { get; }
    public List<Bat> Bats { get; }
    public List<Web> Webs { get; }

    public float Light { get; }          // current radius: 0, LightRadius or FlareRadius
    public float Oil { get; set; }       // 0..MaxOil
    public float FlareCooldown { get; }  // seconds left, 0 = ready
    public int Score { get; }
    public int Delivered { get; }        // total moths delivered
    public int Streak { get; }           // moths in the open harvest, 0 if none
    public int Night { get; }            // starts at 1
    public bool IsOver { get; }
    public IReadOnlyList<GameEvent> Events { get; } // events of the last Step only; cleared at the start of each
}
```

The setters and lists are public so tests can arrange scenes. The UI only reads.

## Who renders what

- **Canvas** (`wwwroot/js/gameInterop.js`, plain 2D context): background, lantern glow and darkness, moths, bats, webs, moonflower, particles and floating points from events. All drawn with shapes and gradients. 800x800 logical, scaled to fit the screen, sharp on high-DPI.
- **Blazor** (`Pages/Game.razor`): menu, HUD (oil bar, score, night, streak), pause, game over, leaderboard, touch buttons.
- Loop: `requestAnimationFrame` in JS → `[JSInvokable]` C# tick → `Engine.Step` → snapshot back to JS. The snapshot format is private to the frontend; prefer one flat `float[]` per frame over many interop calls.

## Input

- Keys: WASD/arrows move, Space flare, Shift shutter (hold), P/Esc pause.
- Touch/mouse: press and drag on the canvas sets `Target`. On-screen Flare and Shutter buttons, usable with a second finger.
- Release all held input on blur; pause when the tab is hidden.

## Score and portal

Same contract as every game (portal `Tech/Architecture.md`).

- `POST api/scores` `{ Value = Score, Kills = Delivered, Level = Night }` with `Authorization: Bearer <localStorage["jwt"]>`, once per run at game over. Guests are not submitted.
- `GET api/leaderboard`, `GET api/scores/me`.
- Portal game slug `duskherd`; `nginx.conf` proxies the three paths to `portal-auth:5001`.
- `index.html` keeps the literal `<base href="/"` and picks up `#portal_token=` like Iron Crypt.
- Local best in `localStorage["dh_highscore"]`.

## Size budget

Engine about 350 lines, UI + JS + CSS about 700.
