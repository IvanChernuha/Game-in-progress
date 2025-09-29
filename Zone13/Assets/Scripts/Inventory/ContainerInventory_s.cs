using Mirror;
using UnityEngine;

public class ContainerInventory_s : NetworkBehaviour
{
    public readonly SyncList<ItemData> items = new SyncList<ItemData>();

    [SyncVar(hook = nameof(OnCapacityChanged))]
    [SerializeField] private int maxSlots = 16;

    private static readonly ItemData EMPTY = new ItemData { itemId = 0, quantity = 0, iconId = 0 };

    public override void OnStartServer()
    {
        base.OnStartServer();
        EnsureInitCapacity();

        // пример наполнения:
        // items[0] = new ItemData { itemId = 1, quantity = 3 };
    }

    void OnCapacityChanged(int oldV, int newV)
    {
        EnsureInitCapacity();
    }

    [Server] public void SetCapacityServer(int newCap)
    {
        maxSlots = Mathf.Clamp(newCap, 1, 64);
        EnsureInitCapacity();
    }

    public int Capacity => maxSlots; // свойство без атрибута — ок

    // ==== helpers (server) ====
    [Server] void EnsureInitCapacity()
    {
        while (items.Count < maxSlots) items.Add(EMPTY);
        while (items.Count > maxSlots) items.RemoveAt(items.Count - 1);
    }

    [Server] public bool Valid(int i) => i >= 0 && i < maxSlots;

    public static ItemData EMPTY_ITEM => EMPTY;
}
