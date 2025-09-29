using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ItemDatabase", menuName = "Inventory/Item Database")]
public class ItemDatabase : ScriptableObject
{
    public List<ItemDefinition> items = new List<ItemDefinition>();

    public ItemDefinition Get(int id)
    {
        for (int i = 0; i < items.Count; i++)
            if (items[i] != null && items[i].id == id) return items[i];
        return null;
    }

    public Sprite GetIcon(int id)
    {
        var def = Get(id);
        return def != null ? def.icon : null;
    }

    public int GetMaxStack(int id)
    {
        var def = Get(id);
        return def != null ? Mathf.Max(1, def.maxStack) : 999;
    }
}

// Resources/ItemDatabase.asset
public static class ItemDB
{
    private static ItemDatabase _inst;
    public static ItemDatabase Inst
    {
        get
        {
            if (_inst == null)
                _inst = Resources.Load<ItemDatabase>("ItemDatabase");
            return _inst;
        }
    }
}
