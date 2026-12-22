namespace Dexterity;

/// <summary>Adds a percentage of the amount before any other PercentIncrease, so percentages in one phase add up instead of compounding.</summary>
public sealed class PercentIncrease : ModifierType
{
    public override string Id => "percentincrease";
    public override string Name => nameof(PercentIncrease);
    public override int Order => 150;
    public override EffectResult Calculate(EffectResult result, ModifierData modifier, EffectContext context, int holderId)
    {
        // Leave out earlier percentage bonuses; Incoming changes only immediate items.
        var groups = result.Items.Where(x => x.EffectTypeId == modifier.EffectTypeId && x.ModifierTypeId != Id && (context.Phase != Phase.Incoming || x.Duration == 0))
            .GroupBy(x => x.Duration).Select(x => (Duration: x.Key, Amount: x.Sum(i => i.Amount))).ToArray();
        foreach (var group in groups.Where(x => x.Amount != 0))
            result.Items.Add(new EffectResultItem
            {
                EffectTypeId = modifier.EffectTypeId!.Value, Amount = group.Amount * modifier.Data["value"] / 100, Duration = group.Duration,
                SourceId = context.OwnerId, InstrumentId = holderId, ModifierTypeId = Id
            });
        return result;
    }
}
