namespace Dexterity;

/// <summary>Raises a non-zero amount to a minimum magnitude, keeping its sign. Several of these do not stack; the highest wins.</summary>
public sealed class AtLeast : ModifierType
{
    public override string Id => "atleast";
    public override string Name => nameof(AtLeast);
    public override int Order => 120;
    public override EffectResult Calculate(EffectResult result, ModifierData modifier, EffectContext context, int holderId)
    {
        var groups = result.Items.Where(x => x.EffectTypeId == modifier.EffectTypeId && (context.Phase != Phase.Incoming || x.Duration == 0))
            .GroupBy(x => x.Duration).Select(x => (Duration: x.Key, Amount: x.Sum(i => i.Amount))).ToArray();
        foreach (var group in groups)
            Add(result, modifier, context, holderId, Math.Sign(group.Amount) * Math.Max(0, modifier.Data["value"] - Math.Abs(group.Amount)), group.Duration);
        return result;
    }
}
