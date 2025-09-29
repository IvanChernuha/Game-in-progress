using UnityEngine;
using UnityEngine.AI;
#if MIRROR
using Mirror;
#endif

#if MIRROR
public class NpcPatrolWithStops : NetworkBehaviour
#else
public class NpcPatrolWithStops : MonoBehaviour
#endif
{
    public Transform[] waypoints;
    public float arriveThreshold = 0.4f;   // when we consider we've arrived
    public float waitAtPoint = 1.0f;       // seconds to idle at waypoint
    public float turnSpeed = 360f;         // deg/sec while turning to face next point
    public string speedParam = "Speed";
    public bool normalizeByAgentSpeed = true;
    public float animDamp = 0.1f;

    NavMeshAgent agent;
    Animator animator;
    int idx;
    bool waiting;
    int speedHash;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        speedHash = Animator.StringToHash(speedParam);
        if (agent) agent.autoBraking = false; // smooth approach, we handle the stop ourselves
    }

#if MIRROR
    public override void OnStartServer()
    {
        base.OnStartServer();
        StartPatrol();
    }
#else
    void Start()
    {
        StartPatrol();
    }
#endif

    void StartPatrol()
    {
        if (agent == null || waypoints == null || waypoints.Length == 0) return;
        idx = Mathf.Clamp(idx, 0, waypoints.Length - 1);
        agent.isStopped = false;
        agent.SetDestination(waypoints[idx].position);
    }

    void Update()
    {
#if MIRROR
        // if (!isServer) return; // server-authoritative
#endif
        if (agent == null) return;

        // Drive animation from actual movement
        if (animator)
        {
            float v = agent.velocity.magnitude;
            if (normalizeByAgentSpeed && agent.speed > 0.01f)
                v = Mathf.Clamp01(v / agent.speed);
            animator.SetFloat(speedHash, v, animDamp, Time.deltaTime);
        }

        if (waiting || agent.pathPending) return;

        // Arrival check
        if (agent.remainingDistance <= Mathf.Max(arriveThreshold, agent.stoppingDistance))
        {
            // Begin wait/turn routine
            StartCoroutine(WaitTurnThenNext());
        }
    }

    System.Collections.IEnumerator WaitTurnThenNext()
    {
        waiting = true;

        // Fully stop to prevent micro-sliding
        agent.isStopped = true;
        agent.ResetPath(); // optional: clear path so remainingDistance won't fire again

        // Determine next waypoint so we know where to face
        int nextIdx = (idx + 1) % waypoints.Length;
        Vector3 toNext = waypoints[nextIdx].position - transform.position;
        toNext.y = 0f;

        // Turn in place toward the next waypoint during the wait time
        float timer = 0f;
        while (timer < waitAtPoint)
        {
            timer += Time.deltaTime;

            if (toNext.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(toNext.normalized);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, targetRot, turnSpeed * Time.deltaTime
                );
            }
            yield return null;
        }

        // Proceed to next waypoint
        idx = nextIdx;
        agent.isStopped = false;
        agent.SetDestination(waypoints[idx].position);

        waiting = false;
    }
}
