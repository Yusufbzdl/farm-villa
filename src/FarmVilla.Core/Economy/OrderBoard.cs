using FarmVilla.Core.Inventory;
using FarmVilla.Data;
using FarmVilla.Data.Models;

namespace FarmVilla.Core.Economy;

public sealed record OrderRequirement(string ItemId, int Quantity);

public sealed class MarketOrder
{
    public required string OrderId { get; init; }
    public required string Title { get; init; }
    public required IReadOnlyList<OrderRequirement> Requirements { get; init; }
    public int RewardGold { get; init; }
    public int RewardXp { get; init; }
    public bool IsCompleted { get; set; }
}

public static class OrderService
{
    public static bool CanFulfill(MarketOrder order, Warehouse warehouse)
    {
        if (order.IsCompleted) return false;
        foreach (var req in order.Requirements)
        {
            if (warehouse.GetQuantity(req.ItemId) < req.Quantity)
                return false;
        }
        return true;
    }

    public static bool TryFulfill(
        MarketOrder order,
        Warehouse warehouse,
        PlayerProgression progression,
        IReadOnlyList<LevelDefinition> levels)
    {
        if (!CanFulfill(order, warehouse)) return false;

        foreach (var req in order.Requirements)
        {
            warehouse.TryConsume(req.ItemId, req.Quantity);
        }

        order.IsCompleted = true;
        if (order.RewardGold > 0) progression.AddGold(order.RewardGold);
        if (order.RewardXp > 0) progression.AddEarnedXp(order.RewardXp, levels);
        return true;
    }

    public static List<MarketOrder> CreateStarterOrders() => new()
    {
        new MarketOrder
        {
            OrderId = "ord_morning_harvest",
            Title = "Sabah Sepeti",
            Requirements = new[] { new OrderRequirement("carrot", 2), new OrderRequirement("wheat", 2) },
            RewardGold = 65,
            RewardXp = 28
        },
        new MarketOrder
        {
            OrderId = "ord_village_bakery",
            Title = "Köy Fırını Siparişi",
            Requirements = new[] { new OrderRequirement("bread", 1), new OrderRequirement("egg", 2) },
            RewardGold = 185,
            RewardXp = 65
        },
        new MarketOrder
        {
            OrderId = "ord_dairy_basket",
            Title = "Mandıra Teslimatı",
            Requirements = new[] { new OrderRequirement("cheese", 1), new OrderRequirement("tomato_sauce", 1) },
            RewardGold = 215,
            RewardXp = 80
        }
    };

    public static MarketOrder CreateDynamicOrder(int sequenceNumber, int playerLevel)
    {
        var pool = new List<(string ItemId, int Qty, int Gold, int Xp)>
        {
            ("carrot", 3, 42, 16),
            ("wheat", 3, 48, 18),
            ("flour", 1, 52, 22)
        };
        if (playerLevel >= 2)
        {
            pool.Add(("egg", 2, 54, 24));
        }
        if (playerLevel >= 4)
        {
            pool.Add(("corn", 2, 52, 24));
            pool.Add(("tomato", 2, 62, 26));
            pool.Add(("milk", 2, 76, 32));
        }
        if (playerLevel >= 6)
        {
            pool.Add(("bread", 1, 145, 50));
            pool.Add(("cheese", 1, 120, 44));
            pool.Add(("strawberry_jam", 1, 160, 56));
        }
        if (playerLevel >= 8)
        {
            pool.Add(("fabric", 1, 140, 52));
        }

        var a = pool[sequenceNumber % pool.Count];
        var b = pool[(sequenceNumber + 1) % pool.Count];
        var reqs = a.ItemId == b.ItemId
            ? new[] { new OrderRequirement(a.ItemId, a.Qty) }
            : new[] { new OrderRequirement(a.ItemId, a.Qty), new OrderRequirement(b.ItemId, b.Qty) };

        var gold = a.ItemId == b.ItemId ? a.Gold : a.Gold + b.Gold;
        var xp = a.ItemId == b.ItemId ? a.Xp : a.Xp + b.Xp;

        return new MarketOrder
        {
            OrderId = $"ord_dyn_{sequenceNumber}_{playerLevel}",
            Title = $"Vadi Siparişi #{sequenceNumber}",
            Requirements = reqs,
            RewardGold = gold,
            RewardXp = xp
        };
    }
}
