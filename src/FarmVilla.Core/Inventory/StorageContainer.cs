namespace FarmVilla.Core.Inventory;

public sealed record AddItemResult(bool Success, int AddedQuantity, int RemainingQuantity, string? Reason);

/// <summary>
/// Capacity-bounded item storage. Guarantees items are never silently discarded on overflow.
/// </summary>
public class StorageContainer
{
    private readonly Dictionary<string, int> _items = new(StringComparer.OrdinalIgnoreCase);

    public int Capacity { get; private set; }
    public int UsedSpace => _items.Values.Sum();
    public int FreeSpace => Math.Max(0, Capacity - UsedSpace);
    public bool IsFull => FreeSpace <= 0;

    public StorageContainer(int capacity)
    {
        if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        Capacity = capacity;
    }

    public IReadOnlyDictionary<string, int> Items => _items;

    public int GetQuantity(string itemId) =>
        _items.TryGetValue(itemId, out var qty) ? qty : 0;

    public bool CanFitAll(int quantity) => quantity >= 0 && FreeSpace >= quantity;

    public AddItemResult TryAddAll(string itemId, int quantity)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return new AddItemResult(false, 0, quantity, "Invalid item id.");
        if (quantity <= 0)
            return new AddItemResult(false, 0, quantity, "Quantity must be positive.");
        if (FreeSpace < quantity)
            return new AddItemResult(false, 0, quantity, "Depo dolu; ürün korunuyor.");

        _items[itemId] = GetQuantity(itemId) + quantity;
        return new AddItemResult(true, quantity, 0, null);
    }

    public bool TryConsume(string itemId, int quantity)
    {
        if (quantity <= 0) return false;
        var current = GetQuantity(itemId);
        if (current < quantity) return false;

        var next = current - quantity;
        if (next == 0) _items.Remove(itemId);
        else _items[itemId] = next;
        return true;
    }

    public void UpgradeCapacity(int additionalSlots)
    {
        if (additionalSlots <= 0) throw new ArgumentOutOfRangeException(nameof(additionalSlots));
        Capacity += additionalSlots;
    }
}

public sealed class Backpack : StorageContainer
{
    public Backpack(int capacity = 20) : base(capacity) { }
}

public sealed class Warehouse : StorageContainer
{
    public Warehouse(int capacity = 100) : base(capacity) { }
}

public static class InventoryTransferService
{
    /// <summary>
    /// Transfers up to <paramref name="quantity"/> from Backpack to Warehouse.
    /// Never loses items if Warehouse is full; transfers only what fits.
    /// </summary>
    public static int TransferToWarehouse(Backpack backpack, Warehouse warehouse, string itemId, int quantity)
    {
        if (quantity <= 0) return 0;
        var available = backpack.GetQuantity(itemId);
        var toMove = Math.Min(Math.Min(available, quantity), warehouse.FreeSpace);
        if (toMove <= 0) return 0;

        if (!backpack.TryConsume(itemId, toMove)) return 0;
        var addResult = warehouse.TryAddAll(itemId, toMove);
        if (!addResult.Success)
        {
            // Rollback safely
            backpack.TryAddAll(itemId, toMove);
            return 0;
        }
        return toMove;
    }

    public static int TransferAllToWarehouse(Backpack backpack, Warehouse warehouse)
    {
        var keys = backpack.Items.Keys.ToList();
        var totalMoved = 0;
        foreach (var itemId in keys)
        {
            totalMoved += TransferToWarehouse(backpack, warehouse, itemId, backpack.GetQuantity(itemId));
        }
        return totalMoved;
    }
}
