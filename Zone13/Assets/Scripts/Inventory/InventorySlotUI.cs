using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;

public class InventorySlotUI : MonoBehaviour,
    IBeginDragHandler, IDragHandler, IEndDragHandler,
    IScrollHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI")]
    public Image icon;
    public Text amountText;
    public Button useButton;
    public Button dropButton;
    public Text splitPreviewText;

    [HideInInspector] public int slotIndex = -1;
    [HideInInspector] public SlotOwner owner = SlotOwner.PlayerInventory;

    private ItemData data;
    private InventoryUI_s ui;

    // ghost
    private GameObject ghostGO;
    private RectTransform ghostRT;
    private Image ghostIcon;
    private Text ghostAmount;
    private CanvasGroup ghostCG;

    // split
    private int  splitPreview = 1;
    private bool isDragging;
    private bool isHovered;

[Header("Ghost Settings")]
public Color ghostBackgroundColor = new Color(0.1176f, 0.1450f, 0.1764f, 0.9f); // #1E252D

    void Update()
    {
        // A) скролл во время перетаскивания (ЛКМ зажата) — работает без движения мышью
        if (isDragging && IsCtrl() && data.itemId != 0 && data.quantity > 1)
        {
            float wheel = Input.mouseScrollDelta.y;
            int step = wheel > 0.05f ? 1 : (wheel < -0.05f ? -1 : 0);
            if (step != 0)
            {
                splitPreview = Mathf.Clamp(splitPreview + step, 1, data.quantity - 1);
                UpdateGhostNumber();
            }
        }

        // B) скролл «на месте», когда просто навёлся на слот (можно убрать, если не нужно)
        if (!isDragging && isHovered && IsCtrl() && data.itemId != 0 && data.quantity > 1)
        {
            float wheel = Input.mouseScrollDelta.y;
            int step = wheel > 0.05f ? 1 : (wheel < -0.05f ? -1 : 0);
            if (step != 0)
            {
                splitPreview = Mathf.Clamp(splitPreview + step, 1, data.quantity - 1);
                RefreshSplitPreviewLabel();
            }
        }
    }

    public void Init(InventoryUI_s ownerUI, SlotOwner slotOwner = SlotOwner.PlayerInventory)
    {
        ui = ownerUI;
        owner = slotOwner;
        Clear();

        if (useButton)
            useButton.onClick.AddListener(() => {
                if (slotIndex >= 0 && (owner==SlotOwner.PlayerInventory || owner==SlotOwner.PlayerToolbar))
                    ui.OnUse(slotIndex);
            });

        if (dropButton)
            dropButton.onClick.AddListener(() => {
                if (slotIndex >= 0 && (owner==SlotOwner.PlayerInventory || owner==SlotOwner.PlayerToolbar))
                    ui.OnDrop(slotIndex);
            });
    }

    public void Set(ItemData d, int index, InventoryUI_s ownerUI, SlotOwner slotOwner = SlotOwner.PlayerInventory)
    {
        ui = ownerUI; owner = slotOwner; slotIndex = index; data = d;
        bool has = (d.itemId != 0 && d.quantity > 0);

        if (icon)
        {
            if (has)
            {
                Sprite sp = (ItemDB.Inst != null) ? ItemDB.Inst.GetIcon(d.itemId) : null;
                icon.sprite = sp; icon.enabled = (sp != null);
                if (sp != null) icon.preserveAspect = true;
            }
            else { icon.sprite = null; icon.enabled = false; }
        }
        if (amountText) amountText.text = has ? d.quantity.ToString() : "";
        if (useButton)  useButton.interactable = has && (owner==SlotOwner.PlayerInventory || owner==SlotOwner.PlayerToolbar);
        if (dropButton) dropButton.interactable = has && (owner==SlotOwner.PlayerInventory || owner==SlotOwner.PlayerToolbar);

        splitPreview = Mathf.Clamp(splitPreview, 1, Mathf.Max(1, d.quantity - 1));
        RefreshSplitPreviewLabel();
    }

    public void Clear()
    {
        slotIndex = -1; data = default;
        if (icon) { icon.enabled = false; icon.sprite = null; }
        if (amountText) amountText.text = "";
        if (useButton) useButton.interactable = false;
        if (dropButton) dropButton.interactable = false;
        splitPreview = 1;
        RefreshSplitPreviewLabel();
        DestroyGhost();
        isDragging = false;
        isHovered = false;
    }

    // -------- Drag
    public void OnBeginDrag(PointerEventData e)
    {
        if (slotIndex < 0 || data.itemId == 0 || data.quantity <= 0) return;
        if (ui == null || ui.dragLayer == null) return;

        isDragging = true;
        if (splitPreviewText) splitPreviewText.text = "";
        CreateGhost(IsCtrl(), GetSplitAmountForDrag());
        ghostRT.position = e.position;
    }

    public void OnDrag(PointerEventData e)
    {
        if (ghostRT == null) return;
        ghostRT.position = e.position;
        // Важно: колесо не обрабатываем здесь, чтобы работало даже без движения мышью (см. Update)
    }

    public void OnEndDrag(PointerEventData e)
    {
        var (targetSlot, isTrash) = RaycastTarget(e);
        DestroyGhost();
        isDragging = false;
        RefreshSplitPreviewLabel();

        if (isTrash) { ui.OnTrashDrop(this, IsCtrl(), GetSplitAmountForDrag()); return; }
        if (targetSlot != null && targetSlot != this)
            ui.OnDropBetweenSlots(this, targetSlot, IsCtrl(), GetSplitAmountForDrag());
    }

    (InventorySlotUI target, bool isTrash) RaycastTarget(PointerEventData e)
    {
        if (EventSystem.current == null) return (null, false);
        var results = new List<RaycastResult>(); EventSystem.current.RaycastAll(e, results);
        InventorySlotUI slot = null; bool trash = false;

        foreach (var r in results)
        {
            if (ui.trashSlot != null && (r.gameObject == ui.trashSlot || r.gameObject.transform.IsChildOf(ui.trashSlot.transform))) { trash = true; break; }
            slot = r.gameObject.GetComponentInParent<InventorySlotUI>(); if (slot != null) break;
        }
        return (slot, trash);
    }

    void CreateGhost(bool ctrlHeld, int splitAmount)
{
    DestroyGhost();
    ghostGO = new GameObject("SlotGhost", typeof(RectTransform), typeof(CanvasGroup));
    ghostGO.transform.SetParent(ui.dragLayer, false);
    ghostRT = ghostGO.GetComponent<RectTransform>();
    ghostRT.sizeDelta = ((RectTransform)transform).rect.size;

    ghostCG = ghostGO.GetComponent<CanvasGroup>();
    ghostCG.blocksRaycasts = false; 
    ghostCG.alpha = 0.9f;

    // Фон призрака с цветом из инспектора
    var bg = ghostGO.AddComponent<Image>(); 
    bg.raycastTarget = false;
    bg.color = ghostBackgroundColor;

    var iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
    iconGO.transform.SetParent(ghostGO.transform, false);
    ghostIcon = iconGO.GetComponent<Image>(); 
    ghostIcon.raycastTarget = false;
    var iconRT = (RectTransform)iconGO.transform;
    iconRT.anchorMin = Vector2.zero; 
    iconRT.anchorMax = Vector2.one; 
    iconRT.offsetMin = Vector2.zero; 
    iconRT.offsetMax = Vector2.zero;

    var amountGO = new GameObject("Amount", typeof(RectTransform), typeof(Text));
    amountGO.transform.SetParent(ghostGO.transform, false);
    ghostAmount = amountGO.GetComponent<Text>(); 
    ghostAmount.raycastTarget = false;
    var amtRT = (RectTransform)amountGO.transform;
    amtRT.anchorMin = new Vector2(1,0); 
    amtRT.anchorMax = new Vector2(1,0); 
    amtRT.pivot = new Vector2(1,0); 
    amtRT.anchoredPosition = new Vector2(-6,6);
    ghostAmount.alignment = TextAnchor.LowerRight;

    if (icon) 
    { 
        ghostIcon.sprite = icon.sprite; 
        ghostIcon.enabled = icon.enabled; 
        ghostIcon.preserveAspect = true; 
    }
    if (amountText) 
    { 
        ghostAmount.font = amountText.font; 
        ghostAmount.fontSize = amountText.fontSize; 
        ghostAmount.color = amountText.color; 
    }

    UpdateGhostNumber();
}

    void DestroyGhost(){ if (ghostGO != null) Destroy(ghostGO); ghostGO = null; ghostRT = null; ghostIcon = null; ghostAmount = null; ghostCG = null; }

    void UpdateGhostNumber()
    {
        if (ghostAmount == null) return;
        if (IsCtrl() && data.quantity > 1)
        {
            int show = Mathf.Clamp(splitPreview, 1, data.quantity - 1);
            ghostAmount.text = (show > 1) ? show.ToString() : "1";
        }
        else
            ghostAmount.text = (data.quantity > 1) ? data.quantity.ToString() : "";
    }

    // событие скролла оставляем как резерв (если не перехватывается другими UI)
    public void OnScroll(PointerEventData e)
    {
        if (isDragging) return; // во время драга обрабатываем в Update
        if (!IsCtrl() || data.itemId == 0 || data.quantity <= 1) return;

        int step = e.scrollDelta.y > 0.05f ? 1 : (e.scrollDelta.y < -0.05f ? -1 : 0);
        if (step == 0) return;

        splitPreview = Mathf.Clamp(splitPreview + step, 1, data.quantity - 1);
        RefreshSplitPreviewLabel();
    }

    void RefreshSplitPreviewLabel()
    {
        if (!splitPreviewText) return;
        bool show = !isDragging && IsCtrl() && data.itemId != 0 && data.quantity > 1;
        splitPreviewText.text = show ? splitPreview.ToString() : "";
    }

    int GetSplitAmountForDrag()
    {
        if (!IsCtrl() || data.itemId == 0 || data.quantity <= 1) return 0;
        return Mathf.Clamp(splitPreview, 1, data.quantity - 1);
    }

    bool IsCtrl() => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

    public void OnPointerEnter(PointerEventData _) { isHovered = true;  RefreshSplitPreviewLabel(); }
    public void OnPointerExit (PointerEventData _) { isHovered = false; RefreshSplitPreviewLabel(); }
}
