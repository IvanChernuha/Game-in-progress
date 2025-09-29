using Mirror;
using UnityEngine;

public class PlayerInventory_s : NetworkBehaviour
{
    public readonly SyncList<ItemData> items = new SyncList<ItemData>();

    [SyncVar(hook = nameof(OnMaxSlotsChanged))]
    [SerializeField] private int maxSlots = 16;

    private static readonly ItemData EMPTY = new ItemData { itemId = 0, quantity = 0, iconId = 0 };
    private InventoryUI_s ui;

    public override void OnStartServer()
    {
        base.OnStartServer();
        EnsureInitCapacity();
        // тест
        items[0] = new ItemData { itemId = 1, quantity = 1 };
        items[1] = new ItemData { itemId = 2, quantity = 5 };
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        items.Callback += OnItemsChanged;

        if (isOwned)
        {
            ui = InventoryUI_s.Instance;
            if (ui != null) ui.Bind(this);
            for (int i = 0; i < items.Count; i++) ui?.SetSlot(i, items[i]);
            ui?.SetCapacity(maxSlots);
        }
    }

    public override void OnStopClient()
    {
        items.Callback -= OnItemsChanged;
        if (isOwned && ui != null) ui.Unbind(this);
    }

    void OnItemsChanged(SyncList<ItemData>.Operation op, int index, ItemData oldI, ItemData newI)
    {
        if (!isOwned || ui == null) return;
        switch (op)
        {
            case SyncList<ItemData>.Operation.OP_ADD:
            case SyncList<ItemData>.Operation.OP_SET:
            case SyncList<ItemData>.Operation.OP_INSERT: ui.SetSlot(index, newI); break;
            case SyncList<ItemData>.Operation.OP_REMOVEAT: ui.ClearSlot(index); break;
            case SyncList<ItemData>.Operation.OP_CLEAR: ui.ClearAll(); break;
        }
        ui.SetCapacity(maxSlots);
    }

    void OnMaxSlotsChanged(int oldV, int newV) { if (isOwned) ui?.SetCapacity(newV); }

    // -------- Client API
    public int Capacity => maxSlots;
    public void AskSetCapacity(int newCapacity)               { if (isOwned) CmdSetCapacity(newCapacity); }
    public void AskPickUp(int itemId, int quantity, int iconId = 0){ if (isOwned) CmdPickUp(itemId, quantity, iconId); }
    public void AskUse(int slotIndex, int amount = 1)         { if (isOwned) CmdUse(slotIndex, amount); }
    public void AskDrop(int slotIndex, int amount = 1)        { if (isOwned) CmdDrop(slotIndex, amount); }
    public void AskSwapSlots(int from, int to)                { if (isOwned) CmdSwap(from, to); }
    public void AskSplit(int slotIndex, int amount)           { if (isOwned) CmdSplitStack(slotIndex, amount); }
    public void AskSplitMove(int from, int to, int amount)    { if (isOwned) CmdSplitMove(from, to, amount); }
    public void AskTrash(int fromSlot, int amount)            { if (isOwned) CmdTrash(fromSlot, amount); }

    // Transfer Player ↔ Container
    public void AskMoveToContainer(NetworkIdentity container, int from, int to, int amount, bool split)
        { if (isOwned) CmdMoveToContainer(container, from, to, amount, split); }
    public void AskMoveFromContainer(NetworkIdentity container, int from, int to, int amount, bool split)
        { if (isOwned) CmdMoveFromContainer(container, from, to, amount, split); }

    // NEW: операции ВНУТРИ контейнера
    public void AskContainerSwap(NetworkIdentity container, int a, int b)
        { if (isOwned) CmdContainerSwap(container, a, b); }
    public void AskContainerSplitMove(NetworkIdentity container, int from, int to, int amount)
        { if (isOwned) CmdContainerSplitMove(container, from, to, amount); }

    // -------- Commands (server)
    [Command] void CmdSetCapacity(int newCap)
    { newCap = Mathf.Clamp(newCap, 1, 64); if (newCap == maxSlots) return; maxSlots = newCap; EnsureInitCapacity(); }

    [Command] void CmdPickUp(int itemId, int quantity, int iconId)
    { if (quantity <= 0) return; EnsureInitCapacity(); SetOrStack(new ItemData { itemId = itemId, quantity = quantity, iconId = iconId }); }

    [Command] void CmdUse(int slot, int amount)
    {
        if (!Valid(slot) || amount <= 0) return; EnsureInitCapacity();
        var d = items[slot]; if (d.itemId == 0 || d.quantity <= 0) return;
        d.quantity -= Mathf.Min(amount, d.quantity); items[slot] = (d.quantity <= 0) ? EMPTY : d;
    }

    [Command] void CmdDrop(int slot, int amount)
    {
        if (!Valid(slot) || amount <= 0) return; EnsureInitCapacity();
        var d = items[slot]; if (d.itemId == 0 || d.quantity <= 0) return;
        d.quantity -= Mathf.Min(amount, d.quantity); items[slot] = (d.quantity <= 0) ? EMPTY : d;
        // TODO: спавн лута
    }

    [Command] void CmdSwap(int a, int b)
    {
        if (!Valid(a) || !Valid(b) || a == b) return; EnsureInitCapacity();
        var A = items[a]; var B = items[b];
        if (B.itemId == 0 || B.quantity <= 0) { items[b] = A; items[a] = EMPTY; return; }
        if (A.itemId == B.itemId && A.itemId != 0)
        {
            int maxStack = ItemDB.Inst ? ItemDB.Inst.GetMaxStack(A.itemId) : 999;
            int free = Mathf.Max(0, maxStack - B.quantity);
            if (free > 0) { int move = Mathf.Min(free, A.quantity); B.quantity += move; A.quantity -= move;
                items[b] = B; items[a] = (A.quantity > 0) ? A : EMPTY; return; }
        }
        items[a] = B; items[b] = A;
    }

    [Command] void CmdSplitMove(int from, int to, int amount)
    {
        if (!Valid(from) || !Valid(to) || amount <= 0) return; EnsureInitCapacity();
        var src = items[from]; if (src.itemId == 0 || src.quantity <= amount) return;
        var dst = items[to];
        if (dst.itemId == 0 || dst.quantity <= 0)
        { src.quantity -= amount; items[from] = (src.quantity <= 0) ? EMPTY : src;
          items[to] = new ItemData { itemId = src.itemId, quantity = amount, iconId = src.iconId }; return; }
        if (dst.itemId == src.itemId)
        { int max = ItemDB.Inst ? ItemDB.Inst.GetMaxStack(dst.itemId) : 999;
          int free = Mathf.Max(0, max - dst.quantity); if (free <= 0) return;
          int mv = Mathf.Min(free, amount); dst.quantity += mv; src.quantity -= mv;
          items[from] = (src.quantity <= 0) ? EMPTY : src; items[to] = dst; }
    }

    [Command] void CmdSplitStack(int slot, int amount)
    {
        if (!Valid(slot) || amount <= 0) return; EnsureInitCapacity();
        var d = items[slot]; if (d.itemId == 0 || d.quantity <= amount) return;
        int empty = FindFirstEmpty(); if (empty == -1) return;
        d.quantity -= amount; items[slot] = d;
        items[empty] = new ItemData { itemId = d.itemId, quantity = amount, iconId = d.iconId };
    }

    [Command] void CmdTrash(int from, int amount)
    {
        if (!Valid(from) || amount <= 0) return; EnsureInitCapacity();
        var d = items[from]; if (d.itemId == 0 || d.quantity <= 0) return;
        d.quantity -= Mathf.Min(amount, d.quantity);
        items[from] = (d.quantity <= 0) ? EMPTY : d;
    }

    // Player -> Container
    [Command] void CmdMoveToContainer(NetworkIdentity containerNI, int from, int to, int amount, bool split)
    {
        if (containerNI == null) return;
        var cont = containerNI.GetComponent<ContainerInventory_s>(); if (cont == null) return;
        if (!Valid(from) || !cont.Valid(to)) return; EnsureInitCapacity();

        var src = items[from]; if (src.itemId == 0 || src.quantity <= 0) return;
        int moveCount = split ? Mathf.Clamp(amount, 1, src.quantity) : src.quantity;
        var dst = cont.items[to];

        if (dst.itemId == 0 || dst.quantity <= 0)
        { cont.items[to] = new ItemData { itemId = src.itemId, quantity = moveCount, iconId = src.iconId };
          src.quantity -= moveCount; items[from] = (src.quantity <= 0) ? EMPTY : src; return; }

        if (dst.itemId == src.itemId)
        { int max = ItemDB.Inst ? ItemDB.Inst.GetMaxStack(dst.itemId) : 999; int free = Mathf.Max(0, max - dst.quantity);
          if (free <= 0) return; int mv = Mathf.Min(free, moveCount);
          dst.quantity += mv; src.quantity -= mv; cont.items[to] = dst; items[from] = (src.quantity <= 0) ? EMPTY : src; return; }

        if (!split) { cont.items[to] = src; items[from] = dst; }
    }

    // Container -> Player
    [Command] void CmdMoveFromContainer(NetworkIdentity containerNI, int from, int to, int amount, bool split)
    {
        if (containerNI == null) return;
        var cont = containerNI.GetComponent<ContainerInventory_s>(); if (cont == null) return;
        if (!cont.Valid(from) || !Valid(to)) return; EnsureInitCapacity();

        var src = cont.items[from]; if (src.itemId == 0 || src.quantity <= 0) return;
        int moveCount = split ? Mathf.Clamp(amount, 1, src.quantity) : src.quantity;
        var dst = items[to];

        if (dst.itemId == 0 || dst.quantity <= 0)
        { items[to] = new ItemData { itemId = src.itemId, quantity = moveCount, iconId = src.iconId };
          src.quantity -= moveCount; cont.items[from] = (src.quantity <= 0) ? ContainerInventory_s.EMPTY_ITEM : src; return; }

        if (dst.itemId == src.itemId)
        { int max = ItemDB.Inst ? ItemDB.Inst.GetMaxStack(dst.itemId) : 999; int free = Mathf.Max(0, max - dst.quantity);
          if (free <= 0) return; int mv = Mathf.Min(free, moveCount);
          dst.quantity += mv; src.quantity -= mv; items[to] = dst; cont.items[from] = (src.quantity <= 0) ? ContainerInventory_s.EMPTY_ITEM : src; return; }

        if (!split) { items[to] = src; cont.items[from] = dst; }
    }

    // NEW: внутри контейнера
    [Command] void CmdContainerSwap(NetworkIdentity containerNI, int a, int b)
    {
        if (containerNI == null) return;
        var cont = containerNI.GetComponent<ContainerInventory_s>(); if (cont == null) return;
        if (!cont.Valid(a) || !cont.Valid(b) || a == b) return;

        var A = cont.items[a]; var B = cont.items[b];

        if (B.itemId == 0 || B.quantity <= 0) { cont.items[b] = A; cont.items[a] = ContainerInventory_s.EMPTY_ITEM; return; }

        if (A.itemId == B.itemId && A.itemId != 0)
        {
            int max = ItemDB.Inst ? ItemDB.Inst.GetMaxStack(A.itemId) : 999;
            int free = Mathf.Max(0, max - B.quantity);
            if (free > 0)
            { int mv = Mathf.Min(free, A.quantity); B.quantity += mv; A.quantity -= mv;
              cont.items[b] = B; cont.items[a] = (A.quantity > 0) ? A : ContainerInventory_s.EMPTY_ITEM; return; }
        }

        cont.items[a] = B; cont.items[b] = A;
    }

    [Command] void CmdContainerSplitMove(NetworkIdentity containerNI, int from, int to, int amount)
    {
        if (containerNI == null) return;
        var cont = containerNI.GetComponent<ContainerInventory_s>(); if (cont == null) return;
        if (!cont.Valid(from) || !cont.Valid(to) || amount <= 0) return;

        var src = cont.items[from]; if (src.itemId == 0 || src.quantity <= amount) return;
        var dst = cont.items[to];

        if (dst.itemId == 0 || dst.quantity <= 0)
        { src.quantity -= amount; cont.items[from] = (src.quantity <= 0) ? ContainerInventory_s.EMPTY_ITEM : src;
          cont.items[to] = new ItemData { itemId = src.itemId, quantity = amount, iconId = src.iconId }; return; }

        if (dst.itemId == src.itemId)
        { int max = ItemDB.Inst ? ItemDB.Inst.GetMaxStack(dst.itemId) : 999; int free = Mathf.Max(0, max - dst.quantity);
          if (free <= 0) return; int mv = Mathf.Min(free, amount);
          dst.quantity += mv; src.quantity -= mv;
          cont.items[from] = (src.quantity <= 0) ? ContainerInventory_s.EMPTY_ITEM : src; cont.items[to] = dst; }
    }

    // -------- helpers
    void EnsureInitCapacity() { while (items.Count < maxSlots) items.Add(EMPTY); while (items.Count > maxSlots) items.RemoveAt(items.Count - 1); }
    int FindFirstEmpty() { for (int i = 0; i < items.Count; i++) if (items[i].itemId == 0 || items[i].quantity <= 0) return i; return -1; }
    void SetOrStack(ItemData add)
    {
        if (add.itemId == 0 || add.quantity <= 0) return;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].itemId == add.itemId && items[i].quantity > 0)
            {
                int max = ItemDB.Inst ? ItemDB.Inst.GetMaxStack(add.itemId) : 999;
                int free = Mathf.Max(0, max - items[i].quantity);
                if (free <= 0) continue;
                int mv = Mathf.Min(free, add.quantity);
                var d = items[i]; d.quantity += mv; items[i] = d;
                add.quantity -= mv; if (add.quantity <= 0) return;
            }
        }
        while (add.quantity > 0)
        {
            int empty = FindFirstEmpty(); if (empty == -1) break;
            int max = ItemDB.Inst ? ItemDB.Inst.GetMaxStack(add.itemId) : 999;
            int put = Mathf.Min(max, add.quantity);
            items[empty] = new ItemData { itemId = add.itemId, quantity = put, iconId = add.iconId };
            add.quantity -= put;
        }
    }
    bool Valid(int i) => i >= 0 && i < maxSlots;
}
