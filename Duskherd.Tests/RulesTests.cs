using System.Numerics;
using Duskherd.Client.Game;
using static Duskherd.Tests.Scene;

namespace Duskherd.Tests;

public class RulesTests
{
    [Fact]
    public void NewRun_MatchesTheSpec()
    {
        var e = new Engine(1);
        Assert.Equal(new Vector2(400, 400), e.Lantern);
        Assert.Equal(140, e.Light);
        Assert.Equal(100, e.Oil);
        Assert.Equal((0, 0, 0, 1), (e.Score, e.Delivered, e.Streak, e.Night));
        Assert.Equal((25, 1, 3), (e.Moths.Count, e.Bats.Count, e.Webs.Count));
        Assert.All(e.Webs, w => Assert.Equal(35, w.Radius));
        Assert.False(e.IsOver);
        Assert.Equal(0, e.FlareCooldown);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    public void Lantern_MovesAt220_DiagonalsNormalized(float x, float y)
    {
        var e = Empty();
        e.Run(1, Move(x, y));
        Assert.Equal(220, Vector2.Distance(e.Lantern, new(400, 400)), 1f);
    }

    [Fact]
    public void Lantern_StopsOnTarget_AndKeysOverrideIt()
    {
        var e = Empty();
        e.Run(2, To(450, 430));
        Assert.True(Vector2.Distance(e.Lantern, new(450, 430)) < 0.1f, e.Lantern.ToString());

        e.Run(0.5f, new InputState(new(-1, 0), new Vector2(800, 430), false, false));
        Assert.True(e.Lantern.X < 450);
    }

    [Fact]
    public void Walls_ClampLantern()
    {
        var e = Empty();
        e.Run(5, Move(-1, -1));
        Assert.InRange(e.Lantern.X, 0, 30);
        Assert.InRange(e.Lantern.Y, 0, 30);
    }

    [Theory]
    [InlineData(false, 84)]
    [InlineData(true, 92)]
    public void Oil_Drains_HalfRateWhenShuttered(bool shutter, float left)
    {
        var e = Empty();
        e.Run(10, shutter ? Shutter : default);
        Assert.Equal(left, e.Oil, 0.1f);
        Assert.Equal(shutter ? 0 : 140, e.Light);
    }

    [Fact]
    public void Flare_CostsOil_LastsPointSix_HasCooldown()
    {
        var e = Empty();
        e.Step(Dt, Flare);
        Assert.Contains(e.Events, x => x.Type == GameEventType.Flared);
        Assert.Equal(300, e.Light);
        Assert.Equal(96, e.Oil, 0.1f);
        Assert.InRange(e.FlareCooldown, 1.9f, 2f);

        e.Run(0.5f);
        Assert.Equal(300, e.Light);
        e.Run(0.2f);
        Assert.Equal(140, e.Light);

        Assert.DoesNotContain(e.Run(0.1f, Flare), x => x.Type == GameEventType.Flared); // cooling down
        e.Run(1.5f);
        Assert.Equal(0, e.FlareCooldown);
        e.Step(Dt, Flare);
        Assert.Contains(e.Events, x => x.Type == GameEventType.Flared);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(100, true)]
    public void Flare_Ignored_WhenLowOilOrShuttered(float oil, bool shutter)
    {
        var e = Empty();
        e.Oil = oil;
        e.Step(Dt, new InputState(default, null, true, shutter));
        Assert.DoesNotContain(e.Events, x => x.Type == GameEventType.Flared);
        Assert.Equal(0, e.FlareCooldown);
        Assert.True(e.Oil > oil - 1);
    }

    [Fact]
    public void Moths_AreLitOnlyInsideTheLight()
    {
        var e = Empty();
        var near = e.AddMoth(500, 400);
        var far = e.AddMoth(650, 400);
        e.Step(Dt, default);
        Assert.True(near.Lit);
        Assert.False(far.Lit);
        e.Step(Dt, Shutter);
        Assert.False(near.Lit);
    }

    [Fact]
    public void LitMoth_FollowsAndCircles_NeverFasterThan130()
    {
        var e = Empty();
        var m = e.AddMoth(530, 400);
        for (int i = 0; i < 300; i++)
        {
            var before = m.Pos;
            e.Step(Dt, default);
            Assert.True(Vector2.Distance(before, m.Pos) / Dt <= 131, "too fast");
        }
        Assert.InRange(Vector2.Distance(m.Pos, e.Lantern), 5, 70);
    }

    [Fact]
    public void RushingLantern_LosesTheTail()
    {
        var e = Empty();
        e.Lantern = new(100, 400);
        var m = e.AddMoth(100, 400);
        e.Run(3, Move(1, 0));
        Assert.False(m.Lit);
    }

    [Theory]
    [InlineData(false, 40)]
    [InlineData(true, 15)]
    public void UnlitMoths_DriftSpeed(bool shutter, float speed)
    {
        var e = Empty();
        var m = e.AddMoth(150, 150);
        e.Run(1, shutter ? Shutter : default); // let it settle
        var before = m.Pos;
        e.Step(Dt, shutter ? Shutter : default);
        Assert.Equal(speed, Vector2.Distance(before, m.Pos) / Dt, 2f);
    }

    [Fact]
    public void Web_HoldsMoth_FlareFreesIt_ThenImmune()
    {
        var e = Empty();
        e.Webs.Add(new Web(new(600, 400), 35));
        var m = e.AddMoth(600, 400);
        e.Step(Dt, default);
        Assert.True(m.Webbed);
        Assert.Contains(e.Events, x => x.Type == GameEventType.Webbed);
        var held = m.Pos;
        e.Run(1);
        Assert.Equal(held, m.Pos);

        e.Step(Dt, Flare);
        Assert.False(m.Webbed);
        Assert.Contains(e.Events, x => x.Type == GameEventType.Freed);
        Assert.InRange(m.Immune, 1.4f, 1.5f);
    }

    [Fact]
    public void Flare_ScaresBats_AwayFromLantern()
    {
        var e = Empty();
        var b = e.AddBat(550, 400);
        e.Step(Dt, Flare);
        Assert.InRange(b.Flee, 1.9f, 2f);
        var before = b.Pos;
        e.Step(Dt, default);
        Assert.Equal(135, (b.Pos.X - before.X) / Dt, 3f);
    }

    [Fact]
    public void Bat_EatsMoth_ThenRests()
    {
        var e = Empty();
        var b = e.AddBat(600, 200);
        e.AddMoth(605, 200);
        e.Webs.Add(new Web(new(605, 200), 35));
        var events = e.Run(0.2f);
        Assert.Contains(events, x => x.Type == GameEventType.Eaten);
        Assert.Empty(e.Moths);
        Assert.InRange(b.Rest, 1.2f, 1.5f);
    }

    [Fact]
    public void Bat_ChasesLitMoth()
    {
        var e = Empty();
        var b = e.AddBat(700, 100);
        var m = e.AddMoth(450, 400);
        var start = Vector2.Distance(b.Pos, m.Pos);
        e.Run(1);
        Assert.True(Vector2.Distance(b.Pos, m.Pos) < start - 50);
    }

    [Fact]
    public void Harvest_TenAtOnce_Scores550_AndRefuelsOil()
    {
        var e = Empty();
        e.Flower = new(400, 400);
        e.Oil = 50;
        for (int i = 0; i < 10; i++) e.AddMoth(400, 400);
        e.Step(Dt, default);
        Assert.Equal((550, 10, 10), (e.Score, e.Delivered, e.Streak));
        Assert.Equal(80, e.Oil, 0.1f);
        Assert.Equal(550, e.Events.Where(x => x.Type == GameEventType.Delivered).Sum(x => x.Amount));
        Assert.Empty(e.Moths);
    }

    [Fact]
    public void HarvestWindow_Refreshes_ThenFlowerMovesAndStreakResets()
    {
        var e = Empty();
        e.Flower = new(400, 400);
        for (int k = 1; k <= 3; k++)
        {
            e.AddMoth(400, 400);
            e.Step(Dt, default);
            Assert.Equal(k, e.Streak);
            e.Run(1.5f);
        }
        Assert.Equal(60, e.Score);
        Assert.Equal(new Vector2(400, 400), e.Flower);

        var events = e.Run(0.7f);
        Assert.Contains(events, x => x.Type == GameEventType.FlowerMoved);
        Assert.Equal(0, e.Streak);
        Assert.True(Vector2.Distance(e.Flower, e.Lantern) >= 300);
        Assert.InRange(e.Flower.X, 0, 800);
        Assert.InRange(e.Flower.Y, 0, 800);
    }

    [Fact]
    public void ThreeHarvests_StartTheNextNight_UpToTheCaps()
    {
        var e = Empty();
        e.AddBat(0, 0); // the engine adds one bat per night, never refills
        for (int harvest = 1; harvest <= 36; harvest++)
        {
            e.Moths.Clear();
            e.Webs.Clear();
            e.Bats.ForEach(b => b.Rest = 10);
            e.Oil = 100;
            e.Flower = e.Lantern;
            e.AddMoth(e.Lantern.X, e.Lantern.Y);
            e.Step(Dt, default);
            var night = 1 + harvest / 3;
            for (int i = 0; i < 150 && !(e.Events.Any(x => x.Type == GameEventType.FlowerMoved)); i++)
            {
                e.Moths.Clear();
                e.Step(Dt, default);
            }
            Assert.Equal(night, e.Night);
            if (harvest % 3 == 0)
            {
                Assert.Equal(Math.Min(night, 5), e.Bats.Count);
                Assert.Equal(Math.Min(2 + night, 8), e.Webs.Count);
                Assert.All(e.Webs, w =>
                {
                    Assert.True(Vector2.Distance(w.Pos, e.Lantern) >= 119, "web on lantern");
                    Assert.True(Vector2.Distance(w.Pos, e.Flower) >= 119, $"web on flower, night {night}");
                });
            }
        }
    }

    [Fact]
    public void Moths_Respawn_UpTo40()
    {
        var e = Empty();
        e.Run(2.5f, Shutter);
        Assert.InRange(e.Moths.Count, 1, 2);
        e.Oil = 100;
        e.Run(60, Shutter);
        Assert.Equal(40, e.Moths.Count);
    }

    [Fact]
    public void OutOfOil_EndsTheRun_AndStepBecomesNoOp()
    {
        var e = Empty();
        e.Oil = 0.01f;
        e.Step(Dt, default);
        Assert.True(e.IsOver);
        Assert.Equal(0, e.Oil);
        Assert.Contains(e.Events, x => x.Type == GameEventType.GameOver);
        var at = e.Lantern;
        e.Step(Dt, Move(1, 0));
        Assert.Equal(at, e.Lantern);
        Assert.Empty(e.Events);
    }

    [Fact]
    public void CoincidentPositions_NeverProduceNaN()
    {
        var e = Empty();
        e.AddMoth(400, 400);
        var bat = e.AddBat(400, 400);
        e.Step(Dt, Flare);              // flee from a bat sitting on the lantern
        e.Step(Dt, To(400, 400));       // target == lantern
        e.Step(0, default);
        e.Run(1);
        Assert.True(float.IsFinite(bat.Pos.X + bat.Pos.Y + e.Lantern.X + e.Lantern.Y));
        Assert.All(e.Moths, m => Assert.True(float.IsFinite(m.Pos.X + m.Pos.Y)));
    }
}
