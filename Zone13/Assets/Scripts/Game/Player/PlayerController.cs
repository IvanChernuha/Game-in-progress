using UnityEngine;
using Mirror;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : NetworkBehaviour
{
    [Header("Move")]
    public float walkSpeed = 5f;
    public float runSpeed = 9f;
    public float crouchSpeed = 2.5f;
    public float jumpHeight = 2f;
    public float gravity = -20f;

    [Header("Crouch")]
    public float standHeight = 2f;
    public float crouchHeight = 1f;
    public KeyCode crouchKey = KeyCode.LeftControl;
    private bool isCrouching = false;
    private int hashCrouch;

    [Header("Ground Check")]
    public LayerMask groundMask;
    public float groundSphereUpOffset = 0.12f;
    [Range(0.6f, 1.0f)] public float groundSphereRadiusK = 0.95f;

    [Header("Camera")]
    [SerializeField] private Camera playerCamera;
    public Transform cameraTarget;
    public float camSmoothTime = 0.08f;
    private Vector3 camVelocity;

    [Header("Animator Parameters")]
    [SerializeField] private string speedParamName = "Speed";
    [SerializeField] private string directionParamName = "Direction";
    [SerializeField] private string shiftParamName = "Shift";
    [SerializeField] private string fallingParamName = "Falling";
    [SerializeField] private string jumpTriggerName = "Jump";
    [SerializeField] private string landingTriggerName = "Landing";

    [Header("Debug")]
    public bool debugGround = false;

    private CharacterController controller;
    private Animator animator;
    private Vector3 velocity;

    private int hashSpeed, hashDir, hashShift, hashFalling, hashJump, hashLanding;

    private int landCount = 0, prevGroundCount = 0;
    const int groundFrames = 3;
    private bool landingDone = true, landingInProgress = false;

    // Ladder
    private bool onLadder = false;
    private Vector3 ladderUp;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        CacheAnimatorHashes();
    }

    void CacheAnimatorHashes()
    {
        hashSpeed   = Animator.StringToHash(speedParamName);
        hashDir     = Animator.StringToHash(directionParamName);
        hashShift   = Animator.StringToHash(shiftParamName);
        hashFalling = Animator.StringToHash(fallingParamName);
        hashJump    = Animator.StringToHash(jumpTriggerName);
        hashLanding = Animator.StringToHash(landingTriggerName);
        hashCrouch  = Animator.StringToHash("Crouch");
    }

    public override void OnStartLocalPlayer()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        if (playerCamera != null)
        {
            playerCamera.gameObject.SetActive(true);
            playerCamera.enabled = true;
            playerCamera.tag = "MainCamera";
        }

        if (controller != null)
            controller.skinWidth = Mathf.Clamp(controller.skinWidth, 0.02f, 0.04f);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        if (!isLocalPlayer || controller == null) return;

        float h = Input.GetAxis("Horizontal");   // -1..1 (влево/вправо)
        float v = Input.GetAxis("Vertical");     // -1..1 (назад/вперёд)
        bool jump = Input.GetKeyDown(KeyCode.Space);
        bool running = Input.GetKey(KeyCode.LeftShift) && v > 0.01f;

        // === Crouch ===
        if (Input.GetKeyDown(crouchKey)) StartCrouch();
        if (Input.GetKeyUp(crouchKey)) TryStand();

        // === Ladder mode ===
        if (onLadder)
        {
            Vector3 climb = ladderUp * v * walkSpeed * Time.deltaTime;
            controller.Move(climb);

            if (v < -0.1f)
                controller.Move(-ladderUp * walkSpeed * Time.deltaTime);

            if (jump)
            {
                ExitLadder();
                CmdExitLadder();
            }

            CmdSyncAnim(h, v, running, false, false, false, isCrouching);
            return;
        }

        // === Ground check ===
        bool grounded = IsGrounded();
        if (grounded) landCount = groundFrames;
        else if (landCount > 0) landCount--;
        bool justLanded = (prevGroundCount == 0 && landCount > 0);
        prevGroundCount = landCount;

        bool isFalling = velocity.y < -0.1f && !grounded;
        if (justLanded) { landingInProgress = false; landingDone = true; }

        if (grounded && velocity.y < 0f)
            velocity.y = -2f;

        // === Jump ===
        if (grounded && jump && landingDone && !landingInProgress)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

            if (animator) animator.SetTrigger(hashJump);
            CmdTriggerJump();

            landingInProgress = true;
            landingDone = false;
        }

        // === Gravity ===
        velocity.y += gravity * Time.deltaTime;

        // === Movement relative to player forward ===
        Vector3 camF = transform.forward; camF.y = 0f; camF.Normalize();
        Vector3 camR = transform.right;   camR.y = 0f; camR.Normalize();

        Vector3 desiredWorldMove = camF * v + camR * h;
        float inputMag = Mathf.Clamp01(new Vector2(h, v).magnitude);
        Vector3 moveDir = desiredWorldMove.sqrMagnitude > 0.0001f ? desiredWorldMove.normalized : Vector3.zero;

        float currentSpeed = isCrouching ? crouchSpeed : (running ? runSpeed : walkSpeed);
        Vector3 planarMove = moveDir * currentSpeed * inputMag * Time.deltaTime;

        Vector3 finalMove = planarMove + new Vector3(0, velocity.y * Time.deltaTime, 0);
        controller.Move(finalMove);

        // === Local Animations ===
        if (animator)
        {
            animator.SetFloat(hashSpeed, v, 0.1f, Time.deltaTime);   // снова передаём v с знаком (-1..+1)
            animator.SetFloat(hashDir, h, 0.1f, Time.deltaTime);
            animator.SetBool(hashFalling, isFalling);
            animator.SetBool(hashShift, running);
            animator.SetBool(hashCrouch, isCrouching);
            if (justLanded) animator.SetTrigger(hashLanding);
        }

        // === Sync to others ===
        CmdSyncAnim(h, v, running, jump, isFalling, justLanded, isCrouching);
    }

    // === Ground check ===
    bool IsGrounded()
    {
        if (controller == null) return false;
        Vector3 bottom = controller.bounds.min;
        Vector3 probePos = bottom + Vector3.up * groundSphereUpOffset;
        float radius = controller.radius * groundSphereRadiusK;

        bool hit = Physics.CheckSphere(probePos, radius, groundMask, QueryTriggerInteraction.Ignore);

        if (debugGround)
            Debug.DrawLine(probePos, probePos + Vector3.up * 0.25f, hit ? Color.green : Color.red, 0f, false);

        return hit;
    }

    // === Ladder API ===
    public void EnterLadder(Vector3 upDir)
    {
        onLadder = true;
        ladderUp = upDir.normalized;
        velocity = Vector3.zero;
    }

    public void ExitLadder()
    {
        onLadder = false;
    }

    [Command] public void CmdEnterLadder(Vector3 upDir) => RpcEnterLadder(upDir);
    [ClientRpc] void RpcEnterLadder(Vector3 upDir) { if (!isLocalPlayer) EnterLadder(upDir); }
    [Command] public void CmdExitLadder() => RpcExitLadder();
    [ClientRpc] void RpcExitLadder() { if (!isLocalPlayer) ExitLadder(); }

    // === Crouch API ===
    void StartCrouch()
    {
        isCrouching = true;
        controller.height = crouchHeight;
        controller.center = new Vector3(0, crouchHeight / 2f, 0);
        CmdSetCrouch(true);
    }

    void TryStand()
    {
        // Проверяем капсулой пространство над головой
        Vector3 start = transform.position + Vector3.up * crouchHeight;
        float checkDist = standHeight - crouchHeight;

        bool blocked = Physics.CheckCapsule(
            start,
            start + Vector3.up * checkDist,
            controller.radius * 0.9f,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        if (blocked) return;

        isCrouching = false;
        controller.height = standHeight;
        controller.center = new Vector3(0, standHeight / 2f, 0);
        CmdSetCrouch(false);
    }

    [Command] void CmdSetCrouch(bool crouch) => RpcSetCrouch(crouch);
    [ClientRpc] void RpcSetCrouch(bool crouch)
    {
        if (!isLocalPlayer && animator)
            animator.SetBool(hashCrouch, crouch);
    }

    // === Mirror RPCs ===
    [Command] void CmdTriggerJump() => RpcTriggerJump();
    [ClientRpc] void RpcTriggerJump() { if (animator && !isLocalPlayer) animator.SetTrigger(hashJump); }

    [Command]
    void CmdSyncAnim(float h, float v, bool run, bool jmp, bool fall, bool land, bool crouch)
        => RpcSyncAnim(h, v, run, jmp, fall, land, crouch);

    [ClientRpc]
    void RpcSyncAnim(float h, float v, bool run, bool jmp, bool fall, bool land, bool crouch)
    {
        if (isLocalPlayer || animator == null) return;

        animator.SetFloat(hashSpeed, v, 0.1f, Time.deltaTime);
        animator.SetFloat(hashDir, h, 0.1f, Time.deltaTime);
        animator.SetBool(hashShift, run);
        animator.SetBool(hashFalling, fall);
        animator.SetBool(hashCrouch, crouch);
        if (jmp) animator.SetTrigger(hashJump);
        if (land) animator.SetTrigger(hashLanding);
    }

    // === Camera smoothing ===
    void LateUpdate()
    {
        if (!isLocalPlayer || playerCamera == null || cameraTarget == null) return;

        playerCamera.transform.position = Vector3.SmoothDamp(
            playerCamera.transform.position,
            cameraTarget.position,
            ref camVelocity,
            camSmoothTime
        );

        playerCamera.transform.rotation = Quaternion.Lerp(
            playerCamera.transform.rotation,
            cameraTarget.rotation,
            Time.deltaTime * 10f
        );
    }
}
