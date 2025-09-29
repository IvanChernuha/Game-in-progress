using UnityEngine;
using Mirror;
using UnityEngine.UI;

public class RadialAnimationWheel : NetworkBehaviour
{
    [Header("Animator Triggers (8 штук)")]
    public string[] animationTriggers = new string[8];

    private GameObject wheelUI;
    private Image[] sectorHighlights;
    private int currentSelection = -1;
    private Vector2 screenCenter;
    private Animator animator;

    void Start()
    {
        animator = GetComponent<Animator>();

        if (!isLocalPlayer)
        {
            enabled = false;
            return;
        }

        // ищем Canvas по имени
        var obj = GameObject.Find("AnimationsCanvas");
        if (obj != null)
        {
            wheelUI = obj;
            var imgs = wheelUI.GetComponentsInChildren<Image>(true);
            sectorHighlights = new Image[8];
            int index = 0;
            foreach (var img in imgs)
            {
                if (img.name.StartsWith("Image") && index < 8)
                {
                    sectorHighlights[index] = img;
                    index++;
                }
            }
            wheelUI.SetActive(false);
        }
        else
        {
            Debug.LogError("❌ Не найден AnimationsCanvas в сцене!");
        }

        screenCenter = new Vector2(Screen.width / 2f, Screen.height / 2f);
    }

    void Update()
    {
        if (!isLocalPlayer || wheelUI == null) return;

        // открыть колесо
        if (Input.GetKeyDown(KeyCode.Y))
        {
            wheelUI.SetActive(true);
            PlayerLookLocker.SetLocked(true); // 🔒 блокируем мышку
            currentSelection = -1;
            HighlightSector(-1);
        }

        // пока держим Y
        if (Input.GetKey(KeyCode.Y))
        {
            Vector2 dir = (Vector2)Input.mousePosition - screenCenter;

            if (dir.magnitude > 50f)
            {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                if (angle < 0) angle += 360f;

                int sector = Mathf.FloorToInt(angle / 45f);

                if (sector != currentSelection)
                {
                    currentSelection = sector;
                    HighlightSector(sector);
                }
            }
            else
            {
                currentSelection = -1;
                HighlightSector(-1);
            }
        }

        // отпустили Y
        if (Input.GetKeyUp(KeyCode.Y))
        {
            wheelUI.SetActive(false);
            PlayerLookLocker.SetLocked(false); // 🔓 возвращаем управление мышкой

            if (currentSelection >= 0 && currentSelection < animationTriggers.Length)
            {
                CmdPlayAnimation(currentSelection);
            }
        }
    }

    void HighlightSector(int sector)
    {
        if (sectorHighlights == null) return;

        for (int i = 0; i < sectorHighlights.Length; i++)
        {
            if (sectorHighlights[i] != null)
                sectorHighlights[i].color = (i == sector) ? Color.yellow : Color.white;
        }
    }

    // Mirror
    [Command]
    void CmdPlayAnimation(int index)
    {
        RpcPlayAnimation(index);
    }

    [ClientRpc]
    void RpcPlayAnimation(int index)
    {
        if (animator != null && index >= 0 && index < animationTriggers.Length)
        {
            animator.SetTrigger(animationTriggers[index]);
        }
    }
}
