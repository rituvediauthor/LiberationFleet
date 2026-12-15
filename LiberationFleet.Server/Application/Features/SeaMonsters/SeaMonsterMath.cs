namespace LiberationFleet.Server.Application.Features.SeaMonsters;

public static class SeaMonsterMath
{
    public static bool HasAtMostTwoDecimalPlaces(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero) == value;

    public static string? MoneyError(decimal value, string label)
    {
        if (!HasAtMostTwoDecimalPlaces(value))
        {
            return $"{label} must be two decimals.";
        }

        return null;
    }

    public static void Vanquish(Domain.Entities.SeaMonster monster, DateTime utcNow)
    {
        monster.AmountRemaining = 0;
        monster.IsVanquished = true;
        monster.VanquishedAt ??= utcNow;
    }
}
