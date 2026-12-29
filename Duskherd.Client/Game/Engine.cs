using System.Numerics;

namespace Duskherd.Client.Game;

public sealed class Engine
{
    // --- tuning: units, seconds, units/s ---
    public const float Size = 800, LightRadius = 140, FlareRadius = 300,
                       FlowerRadius = 50, MaxOil = 100;

    const float LanternSpeed = 220;
    const float FlareTime = 0.6f, FlareCost = 4, FlareCooldownTime = 2, FleeTime = 2;
    const float OilDrain = 1.6f, OilDrainPerNight = 0.15f, OilPerMoth = 3, ShutterDrain = 0.5f;

    const int StartMoths = 25, MaxMoths = 40;
    const float MothSpawnTime = 1.0f, WildSpeed = 40, ShutteredSpeed = 15, LitSpeed = 130;
    const float OrbitRadius = 30, OrbitSpeed = 60, ApproachGain = 4, SteerRate = 8;
    const float TurnsPerSecond = 1;   // wild moths and idle bats pick a new heading about this often
    const float ImmuneTime = 1.5f;

    const float PointsPerStreak = 10, HarvestWindow = 2, FlowerMinDistance = 300;
    const int HarvestsPerNight = 3;

    const int StartBats = 1, MaxBats = 5, StartWebs = 3, MaxWebs = 8;
    const float BatSpeed = 90, BatSpeedPerNight = 8, MaxBatSpeed = 150;
    const float BatIdleFactor = 0.5f, BatFleeFactor = 1.5f, BiteRange = 14, RestTime = 1.5f;
    const float WebRadius = 35, WebClearance = 120;

    readonly Random _rng;
    readonly List<GameEvent> _events = new();
    float _oil = MaxOil, _flareLeft, _harvestLeft, _spawnTimer;
    int _harvests;

    public Vector2 Lantern { get; set; } = new(Size / 2, Size / 2);
    public Vector2 Flower { get; set; }
    public List<Moth> Moths { get; } = new();
    public List<Bat> Bats { get; } = new();
    public List<Web> Webs { get; } = new();

    public float Light { get; private set; } = LightRadius;
    public float Oil { get => _oil; set => _oil = Math.Clamp(value, 0, MaxOil); }
    public float FlareCooldown { get; private set; }
    public int Score { get; private set; }
    public int Delivered { get; private set; }
    public int Streak { get; private set; }
    public int Night { get; private set; } = 1;
    public bool IsOver { get; private set; }
    public IReadOnlyList<GameEvent> Events => _events;

    public Engine(int seed)
    {
        _rng = new Random(seed);
        Flower = NewFlowerSpot();
        PlaceWebs();
        for (var i = 0; i < StartBats; i++) Bats.Add(new Bat { Pos = EdgePoint() });
        for (var i = 0; i < StartMoths; i++)
            Moths.Add(new Moth { Pos = RandomPoint(0), Vel = RandomDirection() * WildSpeed });
    }

    public void Step(float dt, in InputState input)
    {
        _events.Clear();
        if (IsOver) return;

        TickTimers(dt);
        MoveLantern(dt, input);
        if (input.Flare && !input.Shutter && FlareCooldown <= 0 && Oil > FlareCost) Flare();
        Light = input.Shutter ? 0 : _flareLeft > 0 ? FlareRadius : LightRadius;
        if (Streak > 0 && _harvestLeft <= 0) CloseHarvest();
        SpawnMoths(dt);
        MoveMoths(dt, input.Shutter);
        Deliver();
        MoveBats(dt);

        Oil -= (OilDrain + OilDrainPerNight * (Night - 1)) * (input.Shutter ? ShutterDrain : 1) * dt;
        if (Oil <= 0)
        {
            IsOver = true;
            Emit(GameEventType.GameOver, Lantern);
        }
    }

    // Runs before anything sets a timer, so a freshly set timer reads its full value after the step.
    void TickTimers(float dt)
    {
        FlareCooldown = Math.Max(0, FlareCooldown - dt);
        _flareLeft -= dt;
        _harvestLeft -= dt;
        foreach (var m in Moths) m.Immune = Math.Max(0, m.Immune - dt);
        foreach (var b in Bats)
        {
            b.Flee = Math.Max(0, b.Flee - dt);
            b.Rest = Math.Max(0, b.Rest - dt);
        }
    }

    void MoveLantern(float dt, in InputState input)
    {
        var pos = Lantern;
        var move = input.Move;
        if (move != Vector2.Zero)
        {
            if (move.LengthSquared() > 1) move = Vector2.Normalize(move);
            pos += move * LanternSpeed * dt;
        }
        else if (input.Target is { } target)
        {
            var to = target - pos;
            var step = LanternSpeed * dt;
            pos = to.Length() <= step ? target : pos + Vector2.Normalize(to) * step;
        }
        Lantern = Clamp(pos);
    }

    void Flare()
    {
        Oil -= FlareCost;
        _flareLeft = FlareTime;
        FlareCooldown = FlareCooldownTime;
        Emit(GameEventType.Flared, Lantern);
        foreach (var b in Bats)
            if (Vector2.Distance(b.Pos, Lantern) <= FlareRadius) b.Flee = FleeTime;
        foreach (var m in Moths)
        {
            if (!m.Webbed || Vector2.Distance(m.Pos, Lantern) > FlareRadius) continue;
            m.Webbed = false;
            m.Immune = ImmuneTime;
            Emit(GameEventType.Freed, m.Pos);
        }
    }

    void SpawnMoths(float dt)
    {
        if (Moths.Count >= MaxMoths) { _spawnTimer = 0; return; }
        _spawnTimer += dt;
        if (_spawnTimer < MothSpawnTime) return;
        _spawnTimer -= MothSpawnTime;
        var pos = EdgePoint();
        var inward = Toward(pos, new Vector2(Size / 2, Size / 2));
        Moths.Add(new Moth { Pos = pos, Vel = inward * WildSpeed });
    }

    void MoveMoths(float dt, bool shuttered)
    {
        foreach (var m in Moths)
        {
            m.Lit = !m.Webbed && Light > 0 && Vector2.Distance(m.Pos, Lantern) <= Light;
            if (m.Webbed) { m.Vel = Vector2.Zero; continue; }

            if (m.Lit)
            {
                // Pull onto the orbit ring, plus a sideways component to circle it.
                var to = Lantern - m.Pos;
                var dist = to.Length();
                var dir = dist > 0.001f ? to / dist : Vector2.UnitX;
                var desired = dir * ((dist - OrbitRadius) * ApproachGain) + new Vector2(-dir.Y, dir.X) * OrbitSpeed;
                if (desired.Length() > LitSpeed) desired = Vector2.Normalize(desired) * LitSpeed;
                m.Vel = Vector2.Lerp(m.Vel, desired, Math.Min(1, SteerRate * dt));
            }
            else m.Vel = Wander(m.Vel, shuttered ? ShutteredSpeed : WildSpeed, dt);

            (m.Pos, m.Vel) = Advance(m.Pos, m.Vel, dt);

            if (m.Immune > 0 || !Webs.Any(w => Vector2.Distance(w.Pos, m.Pos) < w.Radius)) continue;
            m.Webbed = true;
            m.Lit = false;
            m.Vel = Vector2.Zero;
            Emit(GameEventType.Webbed, m.Pos);
        }
    }

    void Deliver()
    {
        for (var i = Moths.Count - 1; i >= 0; i--)
        {
            var m = Moths[i];
            if (!m.Lit || Vector2.Distance(m.Pos, Flower) > FlowerRadius) continue;
            Moths.RemoveAt(i);
            Streak++;
            var points = (int)PointsPerStreak * Streak;
            Score += points;
            Delivered++;
            Oil += OilPerMoth;
            _harvestLeft = HarvestWindow;
            Emit(GameEventType.Delivered, m.Pos, points);
        }
    }

    void CloseHarvest()
    {
        Streak = 0;
        Flower = NewFlowerSpot();
        Emit(GameEventType.FlowerMoved, Flower);
        if (++_harvests % HarvestsPerNight != 0) return;

        Night++;
        if (Bats.Count < Math.Min(MaxBats, StartBats + Night - 1)) Bats.Add(new Bat { Pos = EdgePoint() });
        PlaceWebs();
        Emit(GameEventType.NightStarted, Lantern, Night);
    }

    void MoveBats(float dt)
    {
        var speed = Math.Min(MaxBatSpeed, BatSpeed + BatSpeedPerNight * (Night - 1));
        foreach (var b in Bats)
        {
            if (b.Flee > 0) b.Vel = Toward(Lantern, b.Pos) * speed * BatFleeFactor;
            else if (b.Rest <= 0 && Prey(b.Pos) is { } target) b.Vel = Toward(b.Pos, target.Pos) * speed;
            else b.Vel = Wander(b.Vel, speed * BatIdleFactor, dt);

            (b.Pos, b.Vel) = Advance(b.Pos, b.Vel, dt);

            if (b.Flee > 0 || b.Rest > 0) continue;
            if (Prey(b.Pos) is not { } meal || Vector2.Distance(b.Pos, meal.Pos) >= BiteRange) continue;
            Moths.Remove(meal);
            b.Rest = RestTime;
            Emit(GameEventType.Eaten, meal.Pos);
        }
    }

    // Nearest moth a bat can find: lit, or stuck in a web.
    Moth? Prey(Vector2 from) =>
        Moths.Where(m => m.Lit || m.Webbed).MinBy(m => Vector2.DistanceSquared(from, m.Pos));

    void PlaceWebs()
    {
        Webs.Clear();
        var count = Math.Min(MaxWebs, StartWebs + Night - 1);
        while (Webs.Count < count)
        {
            var p = RandomPoint(WebRadius);
            if (Vector2.Distance(p, Lantern) >= WebClearance && Vector2.Distance(p, Flower) >= WebClearance)
                Webs.Add(new Web(p, WebRadius));
        }
    }

    Vector2 NewFlowerSpot()
    {
        Vector2 p;
        do p = RandomPoint(FlowerRadius); while (Vector2.Distance(p, Lantern) < FlowerMinDistance);
        return p;
    }

    Vector2 Wander(Vector2 vel, float speed, float dt)
    {
        var turn = vel == Vector2.Zero || _rng.NextSingle() < TurnsPerSecond * dt;
        return (turn ? RandomDirection() : Vector2.Normalize(vel)) * speed;
    }

    // Moves and keeps inside the walls, bouncing the velocity off any wall hit.
    static (Vector2 Pos, Vector2 Vel) Advance(Vector2 pos, Vector2 vel, float dt)
    {
        var next = pos + vel * dt;
        var inside = Clamp(next);
        if (inside.X != next.X) vel.X = -vel.X;
        if (inside.Y != next.Y) vel.Y = -vel.Y;
        return (inside, vel);
    }

    static Vector2 Clamp(Vector2 p) => Vector2.Clamp(p, Vector2.Zero, new Vector2(Size));

    static Vector2 Toward(Vector2 from, Vector2 to) =>
        from == to ? Vector2.UnitX : Vector2.Normalize(to - from);

    Vector2 RandomDirection()
    {
        var a = _rng.NextSingle() * MathF.Tau;
        return new Vector2(MathF.Cos(a), MathF.Sin(a));
    }

    Vector2 RandomPoint(float margin) =>
        new Vector2(margin) + new Vector2(_rng.NextSingle(), _rng.NextSingle()) * (Size - 2 * margin);

    Vector2 EdgePoint()
    {
        var t = _rng.NextSingle() * Size;
        return _rng.Next(4) switch { 0 => new(t, 0), 1 => new(t, Size), 2 => new(0, t), _ => new(Size, t) };
    }

    void Emit(GameEventType type, Vector2 pos, int amount = 0) => _events.Add(new GameEvent(type, pos, amount));
}
