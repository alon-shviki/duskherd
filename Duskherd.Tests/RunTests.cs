using System.Numerics;
using Duskherd.Client.Game;
using Xunit.Abstractions;
using static Duskherd.Tests.Scene;

namespace Duskherd.Tests;

public class RunTests(ITestOutputHelper output)
{
    private static InputState RandomInput(Random r)
    {
        Vector2 V() => new(r.Next(-1, 2), r.Next(-1, 2));
        Vector2? target = r.Next(3) == 0 ? new Vector2(r.Next(-200, 1000), r.Next(-200, 1000)) : null;
        return new(r.Next(2) == 0 ? V() : default, target, r.Next(40) == 0, r.Next(6) == 0);
    }

    private static bool Inside(Vector2 p) =>
        p.X >= 0 && p.X <= Engine.Size && p.Y >= 0 && p.Y <= Engine.Size; // false for NaN

    [Fact]
    public void RandomInput_LongRuns_StayValid()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var e = new Engine(seed);
            var r = new Random(seed);
            var input = RandomInput(r);
            var score = 0;
            for (int i = 0; i < 40_000 && !e.IsOver; i++)
            {
                if (i % 30 == 0) input = RandomInput(r);
                else input = input with { Flare = r.Next(60) == 0 };
                if (seed % 2 == 0) e.Oil = Engine.MaxOil; // keep half the runs alive for the full ~11 min
                if (seed % 4 == 0 && i % 300 == 0) e.Flower = e.Lantern; // force harvests and late nights
                e.Step(r.Next(10) == 0 ? 0.05f : Dt, input);

                var at = $"seed {seed} step {i}";
                Assert.True(Inside(e.Lantern), at + " lantern");
                Assert.True(Inside(e.Flower), at + " flower");
                Assert.True(e.Moths.All(m => Inside(m.Pos)), at + " moth");
                Assert.True(e.Bats.All(b => Inside(b.Pos)), at + " bat");
                Assert.True(e.Oil >= 0 && e.Oil <= Engine.MaxOil, at + " oil " + e.Oil);
                Assert.True(e.Moths.Count <= 40 && e.Bats.Count <= 5 && e.Webs.Count <= 8, at + " counts");
                Assert.True(e.Score >= score, at + " score");
                score = e.Score;
            }
        }
    }

    [Fact]
    public void SameSeedSameInput_SameRun()
    {
        (int, int, float, Vector2, Vector2) Play()
        {
            var e = new Engine(7);
            var r = new Random(7);
            for (int i = 0; i < 5000; i++) e.Step(Dt, RandomInput(r));
            return (e.Score, e.Moths.Count, e.Oil, e.Lantern, e.Moths[0].Pos);
        }
        Assert.Equal(Play(), Play());
    }

    /// <summary>Gather up to <paramref name="flock"/> moths, lead them to the flower, flare at threats.</summary>
    private static InputState Bot(Engine e, ref bool delivering, int flock)
    {
        var lit = e.Moths.Count(m => m.Lit);
        if (lit >= flock) delivering = true;
        if (lit == 0 && e.Streak == 0) delivering = false;

        var wild = e.Moths.Where(m => !m.Lit && !m.Webbed)
            .OrderBy(m => Vector2.DistanceSquared(m.Pos, e.Lantern)).FirstOrDefault();
        var goal = delivering || wild is null ? e.Flower : wild.Pos;

        // Do not outrun the tail: wait while the farthest follower is near the edge of the light.
        var tail = e.Moths.Where(m => m.Lit).Select(m => Vector2.Distance(m.Pos, e.Lantern)).DefaultIfEmpty(0).Max();
        Vector2? target = tail > 105 ? e.Lantern : goal;

        var threat = e.Bats.Any(b => b.Flee <= 0 && b.Rest <= 0 &&
            e.Moths.Any(m => (m.Lit || m.Webbed) && Vector2.Distance(m.Pos, b.Pos) < 60));
        var stuck = e.Moths.Count(m => m.Webbed && Vector2.Distance(m.Pos, e.Lantern) < Engine.FlareRadius);
        return new(default, target, e.FlareCooldown == 0 && e.Oil > 20 && (threat || stuck >= 3), false);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void Balance_CompetentBotScores_AndRunsEventuallyEnd(int flock)
    {
        var runs = new List<(int Score, int Delivered, int Night, float Seconds)>();
        for (int seed = 0; seed < 20; seed++)
        {
            var e = new Engine(seed);
            var delivering = false;
            var steps = 0;
            while (!e.IsOver && steps < 60 * 60 * 20)
            {
                e.Step(Dt, Bot(e, ref delivering, flock));
                steps++;
            }
            runs.Add((e.Score, e.Delivered, e.Night, steps * Dt));
        }
        var report = $"flock {flock}: score avg {runs.Average(r => r.Score):F0} min {runs.Min(r => r.Score)} max {runs.Max(r => r.Score)}; " +
            $"delivered {runs.Average(r => r.Delivered):F0}; night {runs.Average(r => r.Night):F1} max {runs.Max(r => r.Night)}; " +
            $"seconds {runs.Average(r => r.Seconds):F0} max {runs.Max(r => r.Seconds):F0}";
        output.WriteLine(report);
        Assert.True(runs.Average(r => r.Delivered) >= 30, report);
        Assert.True(runs.Average(r => r.Night) >= 2, report);
        Assert.True(runs.Max(r => r.Seconds) < 20 * 60 - 1, "never ends: " + report);
    }

    [Fact]
    public void IdlePlayer_RunEnds()
    {
        var e = new Engine(3);
        e.Run(70);
        Assert.True(e.IsOver);
    }
}
