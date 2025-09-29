using UnityEngine;

[RequireComponent(typeof(Collider))]
public class LadderZone : MonoBehaviour
{
    public Vector3 upDirection = Vector3.up;

    private void OnTriggerEnter(Collider other)
    {
        Debug.Log($"🚪 [LadderZone] Trigger ENTER by: {other.name}");

        var pc = other.GetComponent<PlayerController>();
        if (pc != null)
        {
            Debug.Log($"✅ [LadderZone] Found PlayerController on {other.name}, isLocal={pc.isLocalPlayer}");

            if (pc.isLocalPlayer)
            {
                Debug.Log("⬆️ [LadderZone] Local player entering ladder, enabling ladder locally + sync to server");
                pc.EnterLadder(upDirection);
                pc.CmdEnterLadder(upDirection);
            }
        }
        else
        {
            Debug.Log("❌ [LadderZone] No PlayerController found on: " + other.name);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        Debug.Log($"🚪 [LadderZone] Trigger EXIT by: {other.name}");

        var pc = other.GetComponent<PlayerController>();
        if (pc != null)
        {
            Debug.Log($"✅ [LadderZone] Found PlayerController on {other.name}, isLocal={pc.isLocalPlayer}");

            if (pc.isLocalPlayer)
            {
                Debug.Log("⬇️ [LadderZone] Local player exiting ladder, disabling ladder locally + sync to server");
                pc.ExitLadder();
                pc.CmdExitLadder();
            }
        }
        else
        {
            Debug.Log("❌ [LadderZone] No PlayerController found on: " + other.name);
        }
    }
}
