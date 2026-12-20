namespace LiberationFleet.Server.Domain.Enums;

/// <summary>
/// Sea monsters are financial hurdles the crew vanquishes (attacks lower health).
/// Treasure maps are assets the crew acquires or maintains (voyages raise progress).
/// Both share funding, targeting, and gift mechanics.
/// </summary>
public enum SeaMonsterKind
{
    SeaMonster = 0,
    TreasureMap = 1
}
