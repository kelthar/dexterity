namespace Dexterity;

public interface IWorldLogic
{
    double GetDistance(int firstId, int secondId);
    RelationKind GetRelationKind(int firstId, int secondId);
    /// <summary>Gets components whose Passive/Incoming modifiers currently reach the target without a relation. Must not resolve effects.</summary>
    IEnumerable<int> GetAurasInRange(int targetId) => Array.Empty<int>();
}
