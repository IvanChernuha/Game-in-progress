using Mirror;
using UnityEngine;

public class InteractRaycast : NetworkBehaviour
{
    [Header("Refs")]
    public Camera playerCamera;                 // если пусто — возьмём Camera.main
    public PlayerPickup_s pickup;               // на том же объекте; если пусто — GetComponent

    [Header("Distances")]
    public float useDistance = 3.0f;            // дистанция для E
    public float pickupDistance = 3.0f;         // дистанция подбора

    [Header("Layers")]
    public LayerMask interactMask = ~0;         // слои контейнеров и предметов

    [Header("Keys")]
    public KeyCode interactKey = KeyCode.E;

    [Header("Auto Close")]
    public float autoCloseDistance = 4.0f;
    public float outOfSightCloseDelay = 0.35f;
    public bool  requireLineOfSightToStayOpen = true;

    float outOfSightTimer = 0f;

    void Awake()
    {
        if (!pickup) pickup = GetComponent<PlayerPickup_s>();
    }

    void Update()
    {
        if (!isLocalPlayer) return;

        var ui  = InventoryUI_s.Instance;
        var cam = playerCamera ? playerCamera : Camera.main;
        if (!cam) return;

        // --- Луч вперёд
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        Physics.Raycast(ray, out RaycastHit hit, Mathf.Max(useDistance, pickupDistance), interactMask, QueryTriggerInteraction.Collide);

        // на что смотрим?
        WorldItem_s world = null;
        ContainerInventory_s contHit = null;
        if (hit.collider)
        {
            world   = hit.collider.GetComponentInParent<WorldItem_s>();
            contHit = hit.collider.GetComponentInParent<ContainerInventory_s>();
        }

        // --- Иконка руки (если шкаф закрыт)
        if (ui)
        {
            bool showHand = (!ui.IsContainerOpen && (world != null || contHit != null));
            ui.SetHandVisible(showHand);
        }

        // --- Автозакрытие, если шкаф открыт
        if (ui && ui.IsContainerOpen && ui.CurrentContainer)
        {
            var opened = ui.CurrentContainer;

            float dist = Vector3.Distance(cam.transform.position, opened.transform.position);
            bool tooFar = dist > autoCloseDistance;

            bool lostSight = false;
            if (requireLineOfSightToStayOpen)
                lostSight = (contHit != opened);

            if (tooFar)
            {
                ui.CloseAllExceptToolbar();
                return;
            }

            if (requireLineOfSightToStayOpen)
            {
                if (lostSight)
                {
                    outOfSightTimer += Time.deltaTime;
                    if (outOfSightTimer >= outOfSightCloseDelay)
                    {
                        ui.CloseAllExceptToolbar();
                        return;
                    }
                }
                else outOfSightTimer = 0f;
            }
        }

        // --- Взаимодействие E
        if (Input.GetKeyDown(interactKey))
        {
            if (!ui) return;

            // Если открыт шкаф — закрыть (как по E/I)
            if (ui.IsContainerOpen)
            {
                if (contHit == null || contHit == ui.CurrentContainer)
                    ui.CloseAllExceptToolbar();
                return;
            }

            // 1) прицел на шкаф — открыть
            if (contHit && hit.distance <= useDistance)
            {
                ui.BindContainer(contHit);
                return;
            }

            // 2) прицел на предмет — подобрать
            if (world && hit.distance <= pickupDistance && pickup)
            {
                pickup.TryPickup(world);
                return;
            }
        }
    }
}
