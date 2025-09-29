using Mirror;
using UnityEngine;

[RequireComponent(typeof(NetworkIdentity))]
[DisallowMultipleComponent]
public class WorldItem_s : NetworkBehaviour
{
    [Header("Item")]
    public int itemId;
    public int quantity = 1;

    [Header("Pickup")]
    [Tooltip("Для удобства можно назначить коллайдер (иначе возьмём любой на объекте)")]
    public Collider mainCollider;

    void Reset()
    {
        mainCollider = GetComponentInChildren<Collider>();
    }

    public override void OnStartServer()
    {
        quantity = Mathf.Max(1, quantity);
    }

    [Server]
    public void ServerSetQuantity(int q)
    {
        quantity = q;
        if (quantity <= 0)
        {
            // полностью подобрали — уничтожаем сетевой объект
            NetworkServer.Destroy(gameObject);
        }
    }
}
