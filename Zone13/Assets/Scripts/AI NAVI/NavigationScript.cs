using UnityEngine;
using UnityEngine.AI;

public class Patrol : MonoBehaviour
{
    public Transform[] waypoints;
    int index;
    NavMeshAgent agent;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.autoBraking = false; // smoother transitions
    }

    void Start()
    {
        if (waypoints == null || waypoints.Length == 0) return;
        index = 0;
        agent.SetDestination(waypoints[index].position);
    }

    void Update()
    {
        if (!agent.pathPending && agent.remainingDistance <= 0.5f)
        {
            index = (index + 1) % waypoints.Length;
            agent.SetDestination(waypoints[index].position);
        }
    }
}

/*      mirror version if wont work

using Mirror;
using UnityEngine;
using UnityEngine.AI;

public class NpcPatrol : NetworkBehaviour
{
    public Transform[] waypoints;
    public float arriveThreshold = 0.5f;
    int index;
    NavMeshAgent agent;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.autoBraking = false;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        if (waypoints == null || waypoints.Length == 0) return;
        index = 0;
        agent.SetDestination(waypoints[index].position);
    }

    void Update()
    {
        if (!isServer || agent == null) return;

        // PLACE THE CHECK HERE
        if (!agent.pathPending && agent.remainingDistance <= arriveThreshold)
        {
            index = (index + 1) % waypoints.Length;
            agent.SetDestination(waypoints[index].position);
        }
    }
}

*/
