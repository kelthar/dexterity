using NSubstitute;
using static Dexterity.Tests.Game;

namespace Dexterity.Tests;

public sealed class AuraTests
{
    private static Component Aura(Game g, string type, double value, int effect = Physical)
    {
        var aura = g.Make("Aura");
        aura.ModifierData = new() { Mod(type, effect, value, type == "multiplier" ? "multiplier" : "value", Scope.Passive, Phase.Incoming) };
        return aura;
    }

    private static void Reach(Game g, params int[] ids) => g.Logic.GetAurasInRange(g.Orc.Id).Returns(ids);

    [Fact]
    public void Aura_Should_AffectOnlyTargetsInRange()
    {
        var g = new Game();
        var aura = Aura(g, "percentincrease", 100);
        Reach(g, aura.Id);
        var hit = g.In(g.Hit())[0];
        hit.Sum(Physical).ShouldBe(-20);
        hit.Items.ShouldContain(x => x.Amount == -10 && x.SourceId == g.Orc.Id && x.InstrumentId == aura.Id);
        g.In(g.Hit(target: g.Goblin1))[0].Sum(Physical).ShouldBe(-10);
    }

    [Fact]
    public void Aura_Should_AffectUseAndTick()
    {
        var g = new Game();
        Reach(g, Aura(g, "percentincrease", 100).Id);
        Ok(g.Effects.Use(g.Hero.Id, g.Own("Longsword", MainHand).Id, g.Orc.Id));
        Current(g.Orc).ShouldBe(80);
        g.Store(g.Hit(duration: 1));
        g.Tick();
        Current(g.Orc).ShouldBe(60);
    }

    [Fact]
    public void Aura_Should_IgnoreDuplicatesUnknownAndDeletedComponents()
    {
        var g = new Game();
        var connected = Aura(g, "percentincrease", 100);
        g.Link(g.Orc, connected);
        var deleted = Aura(g, "percentincrease", 100);
        deleted.State = ComponentState.Deleted;
        Reach(g, connected.Id, connected.Id, deleted.Id, 9999);
        g.In(g.Hit())[0].Sum(Physical).ShouldBe(-20);
    }

    [Fact]
    public void Aura_Should_RespectTagsAndIgnoreOtherPhases()
    {
        var g = new Game();
        var aura = Aura(g, "percentincrease", 100);
        aura.ModifierData[0].IncludedTags.Add("sword");
        aura.ModifierData.Add(Mod("decrease", Physical, 5, scope: Scope.Passive));
        aura.ModifierData.Add(Mod("increase", HpBonus, 5, scope: Scope.Passive, phase: Phase.StatsRecalc));
        Reach(g, aura.Id);
        g.Logic.GetAurasInRange(g.Hero.Id).Returns(new[] { aura.Id });
        g.In(g.Hit(instrument: g.Make("Shortbow")))[0].Sum(Physical).ShouldBe(-10);
        g.In(g.Hit(instrument: g.Make("Longsword")))[0].Sum(Physical).ShouldBe(-20);
        g.Out(g.Own("Longsword", MainHand))[0].Sum(Physical).ShouldBe(-10);
        Ok(g.Effects.Recalculate(g.Orc.Id));
        g.Orc.Stats[HP].ModifiedMax.ShouldBe(100);
    }

    [Fact]
    public void AuraLookup_Should_ReturnFailureWhenItThrows()
    {
        var g = new Game();
        g.Logic.GetAurasInRange(g.Orc.Id).Returns(_ => throw new InvalidOperationException("lookup"));
        Fail(g.Effects.Incoming(g.Orc.Id, g.Hit()));
    }

    [Fact]
    public void DefaultLogic_Should_AllowDerivedAuraLookup()
    {
        var g = new Game();
        var aura = Aura(g, "percentincrease", 100);
        g.World.Logic = new DefaultWorldLogic(g.World);
        g.In(g.Hit())[0].Sum(Physical).ShouldBe(-10);
        aura.MetaData["x"] = "50";
        var logic = new RadiusLogic(g.World);
        g.World.Logic = logic;
        logic.Radii[aura.Id] = 50;
        g.In(g.Hit())[0].Sum(Physical).ShouldBe(-20);
        logic.Radii[aura.Id] = 49;
        g.In(g.Hit())[0].Sum(Physical).ShouldBe(-10);
    }

    [Fact]
    public void PercentIncrease_Should_AddUpAndScaleWithMultiplier()
    {
        var g = new Game();
        Reach(g, Aura(g, "percentincrease", 100).Id, Aura(g, "percentincrease", 100).Id);
        g.In(g.Hit())[0].Sum(Physical).ShouldBe(-30);
        Reach(g, Aura(g, "percentincrease", 100).Id, Aura(g, "percentincrease", 100).Id, Aura(g, "multiplier", 2).Id);
        g.In(g.Hit())[0].Sum(Physical).ShouldBe(-60);
    }

    [Fact]
    public void PercentIncrease_Should_CompoundAcrossPhases()
    {
        var g = new Game();
        var sword = g.Own("Longsword", MainHand);
        sword.ModifierData.Add(Mod("percentincrease", Physical, 100));
        sword.ModifierData.Add(Mod("multiplier", Physical, 2, "multiplier"));
        Reach(g, Aura(g, "percentincrease", 100).Id);
        var outgoing = g.Out(sword)[0];
        outgoing.Sum(Physical).ShouldBe(-40);
        g.In(outgoing)[0].Sum(Physical).ShouldBe(-80);
    }

    [Fact]
    public void PercentIncrease_Should_KeepDurationsAndSurviveSaving()
    {
        var g = new Game();
        var dagger = g.Own("PoisonDagger", MainHand);
        dagger.ModifierData.Add(Mod("percentincrease", Poison, 50));
        Ok(g.Effects.Use(g.Hero.Id, dagger.Id, g.Orc.Id));
        g.Orc.Effects.Single().Items.Where(x => x.Duration == 3).Sum(x => x.Amount).ShouldBe(-3);
        Ok(g.Repo.Load(Ok(g.Repo.Save())));
        Ok(g.Effects.Tick(g.Orc.Id, 1));
        Current(Ok(g.Repo.Get(g.Orc.Id))).ShouldBe(93);
    }

    [Theory]
    [InlineData(-1, -3)]
    [InlineData(1, 3)]
    [InlineData(-5, -5)]
    public void AtLeast_Should_RaiseMagnitudeWithoutStacking(double amount, double expected)
    {
        var g = new Game();
        Reach(g, Aura(g, "atleast", 3).Id, Aura(g, "atleast", 2).Id, Aura(g, "atleast", 3).Id);
        g.In(g.Hit(amount: amount))[0].Sum(Physical).ShouldBe(expected);
    }

    [Fact]
    public void AtLeast_Should_LeaveZeroUnchanged()
    {
        var g = new Game();
        Reach(g, Aura(g, "atleast", 3).Id);
        g.In(g.Hit(amount: 0))[0].Sum(Physical).ShouldBe(0);
    }

    private sealed class RadiusLogic(World world) : DefaultWorldLogic(world)
    {
        public Dictionary<int, double> Radii { get; } = new();
        public override IEnumerable<int> GetAurasInRange(int targetId) =>
            Radii.Where(x => GetDistance(x.Key, targetId) <= x.Value).Select(x => x.Key);
    }
}
