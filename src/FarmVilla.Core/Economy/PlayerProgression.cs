using FarmVilla.Data.Models;

namespace FarmVilla.Core.Economy;

public sealed class PlayerProgression
{
    public int Gold { get; private set; }
    public int Diamonds { get; private set; }
    public int EarnedXp { get; private set; }
    public int Level { get; private set; } = 1;

    public PlayerProgression(int startingGold = 100, int startingDiamonds = 0)
    {
        Gold = Math.Max(0, startingGold);
        Diamonds = Math.Max(0, startingDiamonds);
    }

    public void AddGold(int amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        Gold += amount;
    }

    public bool TrySpendGold(int amount)
    {
        if (amount <= 0) return false;
        if (Gold < amount) return false;
        Gold -= amount;
        return true;
    }

    public void AddDiamonds(int amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        Diamonds += amount;
    }

    public bool TrySpendDiamonds(int amount)
    {
        if (amount <= 0) return false;
        if (Diamonds < amount) return false;
        Diamonds -= amount;
        return true;
    }

    public void AddEarnedXp(int xp, IReadOnlyList<LevelDefinition> levels)
    {
        if (xp <= 0) return;
        EarnedXp += xp;
        foreach (var lvl in levels.OrderBy(l => l.Level))
        {
            if (EarnedXp >= lvl.RequiredTotalXp && lvl.Level > Level)
            {
                Level = lvl.Level;
            }
        }
    }
}
