using UnityEngine;
using System;

public static class PlayerLookLocker
{
    public static bool IsLocked { get; private set; }
    public static event Action<bool> OnLockChanged;

    public static void SetLocked(bool locked)
    {
        if (IsLocked == locked) return;
        IsLocked = locked;

        Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible   = locked;

        OnLockChanged?.Invoke(locked);
    }
}
