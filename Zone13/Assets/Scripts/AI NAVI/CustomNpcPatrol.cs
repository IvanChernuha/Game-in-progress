using UnityEngine;
using UnityEngine.AI;
#if MIRROR
using Mirror;
#endif

[System.Serializable]
public class WaypointData
{
    public Transform waypoint;           // the position to walk to
    public float idleTime = 1f;         // how long to wait at this point
    public string idleAnimation = "Idle1"; // animation trigger or state to play
    [TextArea] public string notes = ""; // optional notes for designer
}

#if MIRROR
public class CustomNpcPatrol : NetworkBehaviour
#else
public class CustomNpcPatrol : MonoBehaviour
#endif
{
    [Header("Patrol Setup")]
    public WaypointData[] waypoints;
    public float arriveThreshold = 0.4f;
    public float turnSpeed = 360f;
    
    [Header("Animation")]
    public string speedParam = "Speed";
    public string defaultIdleState = "Idle1"; // fallback if waypoint animation not found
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
        if (agent) agent.autoBraking = false;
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
        if (waypoints[0].waypoint == null) return;
        
        idx = 0;
        agent.isStopped = false;
        agent.SetDestination(waypoints[idx].waypoint.position);
        Debug.Log($"Starting patrol to {waypoints[idx].waypoint.name}");
    }

    void Update()
    {
#if MIRROR
        // if (!isServer) return;
#endif
        if (agent == null || waypoints == null || waypoints.Length == 0) return;
        if (idx < 0 || idx >= waypoints.Length || waypoints[idx].waypoint == null) return;

        // Drive walking animation from actual movement
        if (animator != null)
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
            StartCoroutine(CustomWaitTurnThenNext());
        }
    }

    System.Collections.IEnumerator CustomWaitTurnThenNext()
    {
        waiting = true;

        // Stop the agent
        agent.isStopped = true;
        agent.ResetPath();

        // Get current waypoint's custom settings
        WaypointData currentWP = waypoints[idx];
        float waitTime = currentWP.idleTime;
        string idleAnim = string.IsNullOrEmpty(currentWP.idleAnimation) ? defaultIdleState : currentWP.idleAnimation;

        // Trigger the specific idle animation for this waypoint
        if (animator != null && !string.IsNullOrEmpty(idleAnim))
        {
#if MIRROR
            // Use NetworkAnimator for triggers in networked setup
            NetworkAnimator netAnim = GetComponent<NetworkAnimator>();
            if (netAnim != null)
                netAnim.SetTrigger(idleAnim);
            else
                animator.SetTrigger(idleAnim);
#else
            animator.SetTrigger(idleAnim);
#endif
        }

        Debug.Log($"At waypoint {currentWP.waypoint.name}: waiting {waitTime}s, playing {idleAnim}");

        // Determine next waypoint for rotation
        int nextIdx = (idx + 1) % waypoints.Length;
        Vector3 toNext = waypoints[nextIdx].waypoint.position - transform.position;
        toNext.y = 0f;

        // Wait and turn toward next waypoint
        float timer = 0f;
        while (timer < waitTime)
        {
            timer += Time.deltaTime;

            // Rotate toward next destination while waiting
            if (toNext.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(toNext.normalized);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, targetRot, turnSpeed * Time.deltaTime
                );
            }
            yield return null;
        }

        // Move to next waypoint
        idx = nextIdx;
        agent.isStopped = false;
        agent.SetDestination(waypoints[idx].waypoint.position);
        Debug.Log($"Moving to next waypoint: {waypoints[idx].waypoint.name}");

        waiting = false;
    }
}
