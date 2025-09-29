using UnityEngine;

public class DisableOnUILock : MonoBehaviour
{
    // Кого выключать при открытом UI. Если оставить пустым — соберём автоматически (кроме себя, Camera и AudioListener).
    public Behaviour[] targets;

    void OnEnable()
    {
        if (targets == null || targets.Length == 0)
        {
            var list = new System.Collections.Generic.List<Behaviour>();
            foreach (var b in GetComponents<Behaviour>())
            {
                if (b == this) continue;                 // <-- не выключаем себя!
                if (b is Camera) continue;               // не трогаем рендер
                if (b is AudioListener) continue;        // и звук
                list.Add(b);
            }
            targets = list.ToArray();
        }

        Apply(PlayerLookLocker.IsLocked);
        PlayerLookLocker.OnLockChanged += Apply;
    }

    void OnDisable()
    {
        PlayerLookLocker.OnLockChanged -= Apply;
    }

    void Apply(bool locked)
    {
        if (targets == null) return;
        foreach (var b in targets) if (b) b.enabled = !locked;

        Cursor.visible   = locked;
        Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
    }
}
