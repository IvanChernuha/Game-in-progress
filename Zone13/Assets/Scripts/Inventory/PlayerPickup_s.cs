using Mirror;
using UnityEngine;

[RequireComponent(typeof(PlayerInventory_s))]
public class PlayerPickup_s : NetworkBehaviour
{
    public float serverMaxPickupDistance = 4.0f;   // серверная проверка (античит)

    PlayerInventory_s inv;

    void Awake()
    {
        inv = GetComponent<PlayerInventory_s>();
    }

    public void TryPickup(WorldItem_s world)
    {
        if (!isOwned || world == null) return;
        CmdTryPickup(world.netIdentity);
    }

    [Command]
    void CmdTryPickup(NetworkIdentity worldNI)
    {
        if (worldNI == null) return;
        var world = worldNI.GetComponent<WorldItem_s>();
        if (world == null || world.quantity <= 0) return;

        // серверная проверка дистанции (на всякий случай)
        float dist = Vector3.Distance(transform.position, world.transform.position);
        if (dist > serverMaxPickupDistance) return;

        // пытаемся добавить в инвентарь
        int leftover = Server_AddToInventory(world.itemId, world.quantity);

        if (leftover <= 0) world.ServerSetQuantity(0);     // удалит объект
        else              world.ServerSetQuantity(leftover);
    }

    // --- Сервер: сложить в инвентарь со стакированием
    // Опирается на inv.items (SyncList<ItemData>) и ItemDB.Inst.GetMaxStack
    int Server_AddToInventory(int itemId, int amount)
    {
        if (amount <= 0) return 0;
        int remain = amount;

        var items = inv.items; // SyncList<ItemData>
        int capacity = items.Count; // текущая ёмкость (у тебя так и используется)

        int maxStack = 1;
        if (ItemDB.Inst != null) maxStack = Mathf.Max(1, ItemDB.Inst.GetMaxStack(itemId));

        // 1) дозаполняем существующие стаки
        for (int i = 0; i < capacity && remain > 0; i++)
        {
            var it = items[i];
            if (it.itemId != itemId || it.quantity <= 0) continue;

            int can = Mathf.Max(0, maxStack - it.quantity);
            if (can <= 0) continue;

            int put = Mathf.Min(can, remain);
            it.quantity += put;
            items[i] = it; // SyncList: присваиваем обратно
            remain -= put;
        }

        // 2) заполняем пустые слоты
        for (int i = 0; i < capacity && remain > 0; i++)
        {
            var it = items[i];
            if (it.itemId != 0 && it.quantity > 0) continue;

            int put = Mathf.Min(maxStack, remain);
            it.itemId  = itemId;
            it.quantity = put;
            items[i] = it;
            remain -= put;
        }

        return remain; // что не влезло — останется в мире
    }
}
