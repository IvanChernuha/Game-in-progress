using System.Collections.Generic;
using UnityEngine;
using Mirror;

public class MyNetworkManager : NetworkManager
{
    [Header("Player Prefabs Pool")]
    public List<GameObject> playerPrefabs = new List<GameObject>();

    private readonly List<int> usedIndexes = new List<int>();

    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        if (playerPrefabs.Count == 0)
        {
            Debug.LogError("⚠️ PlayerPrefabs list пустой! Добавь префабы в инспекторе.");
            return;
        }

        // ищем свободный префаб
        int index = GetUniquePrefabIndex();
        if (index == -1)
        {
            Debug.LogError("⚠️ Все префабы уже заняты! Добавь больше вариантов.");
            return;
        }

        GameObject prefab = playerPrefabs[index];
        GameObject player = Instantiate(prefab);

        // сохраняем индекс в identity, чтобы потом освободить
        player.GetComponent<NetworkIdentity>().gameObject.name = prefab.name + "_Instance";
        player.AddComponent<PlayerPrefabIndex>().index = index;

        // регистрируем на сервере
        NetworkServer.AddPlayerForConnection(conn, player);

        // запоминаем, что этот префаб уже занят
        usedIndexes.Add(index);

        Debug.Log($"✅ Игрок {conn.connectionId} заспавнен с префабом {prefab.name}");
    }

    public override void OnServerDisconnect(NetworkConnectionToClient conn)
    {
        if (conn.identity != null)
        {
            var playerIndex = conn.identity.GetComponent<PlayerPrefabIndex>();
            if (playerIndex != null && usedIndexes.Contains(playerIndex.index))
            {
                usedIndexes.Remove(playerIndex.index);
                Debug.Log($"♻️ Освободили слот {playerIndex.index} ({playerPrefabs[playerIndex.index].name})");
            }
        }

        base.OnServerDisconnect(conn);
    }

    private int GetUniquePrefabIndex()
    {
        List<int> freeIndexes = new List<int>();
        for (int i = 0; i < playerPrefabs.Count; i++)
        {
            if (!usedIndexes.Contains(i))
                freeIndexes.Add(i);
        }

        if (freeIndexes.Count == 0)
            return -1;

        return freeIndexes[Random.Range(0, freeIndexes.Count)];
    }
}

// вспомогательный компонент для хранения индекса
public class PlayerPrefabIndex : NetworkBehaviour
{
    public int index;
}
