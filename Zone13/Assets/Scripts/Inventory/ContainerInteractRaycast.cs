using Mirror;
using UnityEngine;

public class ContainerInteractRaycast : NetworkBehaviour
{
    [Header("Refs")]
    public Camera playerCamera;            // если пусто — возьмём Camera.main

    [Header("Use/Open")]
    public float useDistance = 3f;         // дистанция для открытия (E)
    public LayerMask interactMask = ~0;    // слои шкафов
    public KeyCode interactKey = KeyCode.E;

    [Header("Auto Close")]
    public float autoCloseDistance = 4f;   // дальше этого — закрыть
    public float outOfSightCloseDelay = 0.35f; // сколько "не видеть" объект, чтобы закрыть
    public bool  requireLineOfSightToStayOpen = true;

    float outOfSightTimer = 0f;

    void Update()
    {
        if (!isLocalPlayer) return;

        var ui  = InventoryUI_s.Instance;
        var cam = playerCamera != null ? playerCamera : Camera.main;
        if (cam == null) return;

        // --- Raycast вперёд
        ContainerInventory_s hitContainer = null;
        if (Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward),
                            out RaycastHit hit, useDistance, interactMask, QueryTriggerInteraction.Collide))
        {
            hitContainer = hit.collider.GetComponentInParent<ContainerInventory_s>();
        }

        // --- Подсказка-рука (когда контейнер закрыт)
        if (ui != null)
            ui.SetHandVisible(hitContainer != null && !ui.IsContainerOpen);

        // --- Авто-закрытие открытого контейнера
        if (ui != null && ui.IsContainerOpen && ui.CurrentContainer != null)
        {
            var cont = ui.CurrentContainer;
            // расстояние от камеры (или можешь заменить на transform.position игрока)
            float dist = Vector3.Distance(cam.transform.position, cont.transform.position);
            bool tooFar = dist > autoCloseDistance;

            bool lostSight = false;
            if (requireLineOfSightToStayOpen)
            {
                // не попадаем лучом в тот же контейнер
                lostSight = (hitContainer != cont);
            }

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
                else
                {
                    outOfSightTimer = 0f;
                }
            }
        }

        // --- Взаимодействие E (toggle)
        if (Input.GetKeyDown(interactKey))
        {
            var ui2 = InventoryUI_s.Instance;
            if (ui2 == null) return;

            if (ui2.IsContainerOpen)
            {
                // если смотрим на тот же контейнер — закрыть; если промах — тоже закрыть
                if (hitContainer == null || ui2.CurrentContainer == hitContainer)
                    ui2.CloseAllExceptToolbar();
                return;
            }

            if (hitContainer != null)
                ui2.BindContainer(hitContainer);
        }
    }
}
