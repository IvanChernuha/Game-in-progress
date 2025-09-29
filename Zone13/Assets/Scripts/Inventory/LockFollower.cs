using UnityEngine;

public class LockFollower : MonoBehaviour
{
    [Tooltip("Компоненты, которые надо выключать при открытом UI (скрипты движения/взгляда)")]
    public Behaviour[] disableWhenLocked;

    void OnEnable()  { PlayerLookLocker.OnLockChanged += Apply; Apply(PlayerLookLocker.IsLocked); }
    void OnDisable() { PlayerLookLocker.OnLockChanged -= Apply; }

    void Apply(bool locked)
    {
        if (disableWhenLocked == null) return;
        foreach (var b in disableWhenLocked) if (b) b.enabled = !locked;
    }
}
