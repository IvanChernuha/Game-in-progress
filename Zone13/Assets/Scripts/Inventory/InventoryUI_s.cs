using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;

public class InventoryUI_s : MonoBehaviour
{
    public static InventoryUI_s Instance { get; private set; }

    [Header("Refs")]
    public Canvas rootCanvas;

    [Header("Player Inventory UI")]
    public GameObject inventoryPanel;
    public Transform slotsParent;          // сетка ИНВЕНТАРЯ (без первых toolbarSize)
    public GameObject slotPrefab;

    [Header("Toolbar")]
    public GameObject toolbarRoot;
    public Transform toolbarSlotsParent;   // сетка ТУЛБАРА
    public int toolbarSize = 8;

    [Header("Container UI")]
    public GameObject containerPanel;
    public Transform containerSlotsParent;
    public int containerInitialCapacity = 16;

    [Header("UX")]
    public RectTransform dragLayer;
    public GameObject trashSlot;
    public GameObject handIcon;            // <-- иконка руки (UI-объект)
    public KeyCode toggleInventoryKey = KeyCode.I;
    public KeyCode interactKey = KeyCode.E;

    [Header("Layout")]
    public int initialCapacity = 16;

    [Header("Dev")]
    public bool devCapacityHotkeys = false;

    // runtime
    private PlayerInventory_s boundPlayer;
    private ContainerInventory_s boundContainer;

    private InventorySlotUI[] playerSlots = new InventorySlotUI[0];
    private InventorySlotUI[] toolbarSlots = new InventorySlotUI[0];
    private InventorySlotUI[] containerSlots = new InventorySlotUI[0];

    private bool isOpen;

    public bool IsContainerOpen => boundContainer != null;
    public ContainerInventory_s CurrentContainer => boundContainer;
    int InventoryOffset => Mathf.Clamp(toolbarSize, 0, boundPlayer != null ? boundPlayer.Capacity : toolbarSize);

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        if (dragLayer)
        {
            var c = dragLayer.GetComponent<Canvas>(); if (!c) c = dragLayer.gameObject.AddComponent<Canvas>();
            c.overrideSorting = true; c.sortingOrder = 5000;
            if (!dragLayer.GetComponent<GraphicRaycaster>()) dragLayer.gameObject.AddComponent<GraphicRaycaster>();
            dragLayer.SetAsLastSibling();
        }

        if (inventoryPanel) inventoryPanel.SetActive(false);
        if (containerPanel) containerPanel.SetActive(false);
        if (handIcon) handIcon.SetActive(false);
    }

    void Update()
    {
        if (boundPlayer == null || !boundPlayer.isOwned) return;

        if (Input.GetKeyDown(toggleInventoryKey))
        {
            if (boundContainer) CloseAllExceptToolbar();
            else Toggle();
        }

        if (devCapacityHotkeys)
        {
            if (Input.GetKeyDown(KeyCode.LeftBracket))  boundPlayer?.AskSetCapacity(Mathf.Max(1, boundPlayer.Capacity - 1));
            if (Input.GetKeyDown(KeyCode.RightBracket)) boundPlayer?.AskSetCapacity(boundPlayer.Capacity + 1);
        }
    }

    // -------- Hand icon
    public void SetHandVisible(bool visible)
    { if (handIcon) handIcon.SetActive(visible); }

    // -------- Player bind
    public void Bind(PlayerInventory_s inv)
    {
        if (boundPlayer == inv) return;
        boundPlayer = inv;

        EnsureToolbarSlots(toolbarSize);
        EnsurePlayerSlots(Mathf.Max(initialCapacity, inv.items.Count));
        RedrawToolbar();
        RedrawAllPlayer();
    }

    public void Unbind(PlayerInventory_s inv)
    {
        if (boundPlayer != inv) return;
        boundPlayer = null;
        ClearPlayer(); ClearToolbar();
        SetOpen(false, true);
    }

    // -------- Container bind
    public void BindContainer(ContainerInventory_s cont)
    {
        UnsubscribeContainer();
        boundContainer = cont;
        if (boundContainer != null)
            boundContainer.items.Callback += OnContainerItemsChanged;

        // ВАЖНО: видимое количество = ТЕКУЩЕЕ количество элементов SyncList
        EnsureContainerSlots(boundContainer.items.Count);
        RedrawContainer();

        if (containerPanel) containerPanel.SetActive(true);
        if (inventoryPanel) inventoryPanel.SetActive(true);
        PlayerLookLocker.SetLocked(true);      // заморозка камеры
        EnsureEventSystem();
        SetHandVisible(false);
    }

    public void UnbindContainer()
    {
        UnsubscribeContainer();
        boundContainer = null;
        ClearContainer();
        if (containerPanel) containerPanel.SetActive(false);
        if (inventoryPanel) inventoryPanel.SetActive(false);
        PlayerLookLocker.SetLocked(false);     // разморозка
        SetHandVisible(false);
    }

    public void CloseAllExceptToolbar()
    {
        UnbindContainer();
        if (inventoryPanel) inventoryPanel.SetActive(false);
        PlayerLookLocker.SetLocked(false);
        SetHandVisible(false);
    }

    void UnsubscribeContainer()
    {
        if (boundContainer != null)
            boundContainer.items.Callback -= OnContainerItemsChanged;
    }

    void OnContainerItemsChanged(SyncList<ItemData>.Operation op, int index, ItemData oldI, ItemData newI)
    {
        switch (op)
        {
            case SyncList<ItemData>.Operation.OP_ADD:
            case SyncList<ItemData>.Operation.OP_SET:
            case SyncList<ItemData>.Operation.OP_INSERT: SetContainerSlot(index, newI); break;
            case SyncList<ItemData>.Operation.OP_REMOVEAT: ClearContainerSlot(index); break;
            case SyncList<ItemData>.Operation.OP_CLEAR: ClearContainer(); break;
        }
        // Пере-включаем видимость ровно под Count
        EnsureContainerSlots(boundContainer.items.Count);
    }

    // -------- Player slots (инвентарь без хотбара)
    public void SetCapacity(int count) => EnsurePlayerSlots(count);

    public void SetSlot(int realIndex, ItemData data)
    {
        if (realIndex < toolbarSize && realIndex < toolbarSlots.Length)
            toolbarSlots[realIndex].Set(data, realIndex, this, SlotOwner.PlayerToolbar);

        int offset = InventoryOffset;
        if (realIndex >= offset)
        {
            int local = realIndex - offset;
            EnsurePlayerSlots(realIndex + 1);
            if (local >= 0 && local < playerSlots.Length)
                playerSlots[local].Set(boundPlayer.items[realIndex], realIndex, this, SlotOwner.PlayerInventory);
        }
    }

    public void ClearSlot(int realIndex)
    {
        if (realIndex < toolbarSlots.Length) toolbarSlots[realIndex].Clear();
        int offset = InventoryOffset;
        if (realIndex >= offset)
        {
            int local = realIndex - offset;
            if (local >= 0 && local < playerSlots.Length) playerSlots[local].Clear();
        }
    }

    public void ClearAll() { ClearPlayer(); ClearToolbar(); ClearContainer(); }

    void EnsurePlayerSlots(int countReal)
    {
        if (!slotsParent || !slotPrefab) return;
        int offset = Mathf.Clamp(toolbarSize, 0, countReal);
        int need = Mathf.Max(0, countReal - offset);

        if (playerSlots.Length >= need)
        {
            for (int i = 0; i < playerSlots.Length; i++) playerSlots[i].gameObject.SetActive(i < need);
            return;
        }

        var list = new List<InventorySlotUI>(playerSlots);
        while (list.Count < need)
        {
            var go = Instantiate(slotPrefab, slotsParent);
            var uiSlot = go.GetComponent<InventorySlotUI>();
            uiSlot.Init(this, SlotOwner.PlayerInventory);
            list.Add(uiSlot);
        }
        playerSlots = list.ToArray();

        for (int i = 0; i < playerSlots.Length; i++) playerSlots[i].gameObject.SetActive(i < need);
    }

    void RedrawAllPlayer()
    {
        if (boundPlayer == null) return;
        int offset = InventoryOffset;

        RedrawToolbar();

        int need = Mathf.Max(0, boundPlayer.items.Count - offset);
        EnsurePlayerSlots(boundPlayer.items.Count);
        for (int local = 0; local < playerSlots.Length; local++)
        {
            int real = local + offset;
            if (local < need && real < boundPlayer.items.Count)
                playerSlots[local].Set(boundPlayer.items[real], real, this, SlotOwner.PlayerInventory);
            else playerSlots[local].Clear();
        }
    }

    void ClearPlayer() { foreach (var s in playerSlots) if (s) s.Clear(); }

    // -------- Toolbar
    void EnsureToolbarSlots(int count)
    {
        if (toolbarSlotsParent == null || slotPrefab == null) return;
        foreach (var s in toolbarSlots) if (s) Destroy(s.gameObject);
        toolbarSlots = new InventorySlotUI[count];

        for (int i = 0; i < count; i++)
        {
            var go = Instantiate(slotPrefab, toolbarSlotsParent);
            var uiSlot = go.GetComponent<InventorySlotUI>();
            uiSlot.Init(this, SlotOwner.PlayerToolbar);
            toolbarSlots[i] = uiSlot;

            if (boundPlayer != null && i < boundPlayer.items.Count)
                uiSlot.Set(boundPlayer.items[i], i, this, SlotOwner.PlayerToolbar);
        }
    }

    void RedrawToolbar()
    {
        if (boundPlayer == null || toolbarSlots.Length == 0) return;
        for (int i = 0; i < toolbarSlots.Length; i++)
        {
            if (i < boundPlayer.items.Count)
                toolbarSlots[i].Set(boundPlayer.items[i], i, this, SlotOwner.PlayerToolbar);
            else toolbarSlots[i].Clear();
        }
    }

    void ClearToolbar() { foreach (var s in toolbarSlots) if (s) s.Clear(); }

    // -------- Container
    public void SetContainerCapacity(int count) => EnsureContainerSlots(count);

    public void SetContainerSlot(int index, ItemData data)
    {
        EnsureContainerSlots(index + 1);
        containerSlots[index].Set(data, index, this, SlotOwner.Container);
    }

    public void ClearContainerSlot(int index)
    { if (index >= 0 && index < containerSlots.Length) containerSlots[index].Clear(); }

    void EnsureContainerSlots(int visibleCount)
    {
        if (containerSlotsParent == null || slotPrefab == null) return;

        // Пул можно иметь большой, но ВИДИМОСТЬ — ровно visibleCount
        if (containerSlots.Length < visibleCount)
        {
            var list = new List<InventorySlotUI>(containerSlots);
            while (list.Count < visibleCount)
            {
                var go = Instantiate(slotPrefab, containerSlotsParent);
                var uiSlot = go.GetComponent<InventorySlotUI>();
                uiSlot.Init(this, SlotOwner.Container);
                list.Add(uiSlot);
            }
            containerSlots = list.ToArray();
        }

        for (int i = 0; i < containerSlots.Length; i++)
            containerSlots[i].gameObject.SetActive(i < visibleCount);
    }

    void RedrawContainer()
    {
        if (boundContainer == null) return;
        int count = boundContainer.items.Count;
        EnsureContainerSlots(count);

        for (int i = 0; i < containerSlots.Length; i++)
        {
            if (i < count) containerSlots[i].Set(boundContainer.items[i], i, this, SlotOwner.Container);
            else containerSlots[i].Clear();
        }
    }

    void ClearContainer() { foreach (var s in containerSlots) if (s) s.Clear(); }

    // -------- Open/Close (player inventory)
    public void Toggle() => SetOpen(!isOpen, false);
    void SetOpen(bool open, bool force)
    {
        if (!force && isOpen == open) return;
        isOpen = open;
        if (inventoryPanel) inventoryPanel.SetActive(isOpen);
        PlayerLookLocker.SetLocked(isOpen);     // freeze/unfreeze
        if (isOpen) EnsureEventSystem();
    }

    void EnsureEventSystem()
    {
        if (EventSystem.current == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }

    // -------- Routed from slots
    public void OnUse(int slot)  => boundPlayer?.AskUse(slot, 1);
    public void OnDrop(int slot) => boundPlayer?.AskDrop(slot, 1);

    public void OnDropBetweenSlots(InventorySlotUI from, InventorySlotUI to, bool ctrlHeld, int splitAmount)
    {
        if (from.owner == SlotOwner.PlayerInventory || from.owner == SlotOwner.PlayerToolbar)
        {
            if (to.owner == SlotOwner.PlayerInventory || to.owner == SlotOwner.PlayerToolbar)
            {
                if (ctrlHeld) boundPlayer?.AskSplitMove(from.slotIndex, to.slotIndex, splitAmount);
                else          boundPlayer?.AskSwapSlots(from.slotIndex, to.slotIndex);
            }
            else if (to.owner == SlotOwner.Container && boundContainer)
            {
                boundPlayer?.AskMoveToContainer(boundContainer.netIdentity, from.slotIndex, to.slotIndex, ctrlHeld ? splitAmount : 0, ctrlHeld);
            }
        }
        else if (from.owner == SlotOwner.Container && boundContainer)
        {
            if (to.owner == SlotOwner.PlayerInventory || to.owner == SlotOwner.PlayerToolbar)
            {
                boundPlayer?.AskMoveFromContainer(boundContainer.netIdentity, from.slotIndex, to.slotIndex, ctrlHeld ? splitAmount : 0, ctrlHeld);
            }
            else if (to.owner == SlotOwner.Container)
            {
                if (ctrlHeld) boundPlayer?.AskContainerSplitMove(boundContainer.netIdentity, from.slotIndex, to.slotIndex, splitAmount);
                else          boundPlayer?.AskContainerSwap     (boundContainer.netIdentity, from.slotIndex, to.slotIndex);
            }
        }
    }

    public void OnTrashDrop(InventorySlotUI from, bool ctrlHeld, int splitAmount)
    {
        if (from.owner == SlotOwner.PlayerInventory || from.owner == SlotOwner.PlayerToolbar)
        {
            int amount = ctrlHeld ? splitAmount : boundPlayer.items[from.slotIndex].quantity;
            boundPlayer?.AskTrash(from.slotIndex, amount);
        }
    }
}

public enum SlotOwner { PlayerInventory, PlayerToolbar, Container }
