using UnityEngine;

[RequireComponent(typeof(Movement))]
[RequireComponent(typeof(StaminaComponent))]
public class EnemyBehaviour : MonoBehaviour
{
    private enum EnemyState
    {
        Patrol,
        Chase
    }

    [Header("Patrulla")]
    public float waitAtEndTime = 2f;

    [Header("Vision")]
    public Transform eyePoint;
    public float viewDistance = 12f;
    [Range(0f, 180f)] public float viewAngle = 90f;
    public LayerMask visionMask = Physics.DefaultRaycastLayers;
    public bool showVisionInScene = true;

    [Header("Caza")]
    public float searchDuration = 3f;
    public float lookAroundAngle = 45f;
    public float lookAroundSpeed = 2f;
    public float lostSightForwardAdvance = 2f;

    [Header("Correr")]
    public float runSpeedMultiplier = 1.7f;
    [Range(0f, 1f)] public float runResumeStaminaNormalized = 0.2f;
    
    private Movement movement;
    private StaminaComponent staminaComponent;
    private MazeCell cellPosition;
    private Transform player;
    private PlayerController playerController;
    private PlayerMovement playerMovement;

    private PatrolBehaviour patrolBehaviour;
    private ChaseBehaviour chaseBehaviour;

    private EnemyState state;
    private bool sawPlayerLastFrame;
    private bool isRunning;
    private bool runBlockedByExhaustion;
    private float baseWalkSpeed;
    private float stunTimer;
    private const float CoopRetargetInterval = 0.75f;
    private bool findingCoopSurvivor;
    private float nextCoopRetargetTime, nextVision;
    static readonly Unity.Profiling.ProfilerMarker visionMarker=new Unity.Profiling.ProfilerMarker("Quimera.Vision");

    public bool IsRunning => isRunning;
    public bool IsChasing => state == EnemyState.Chase;
    public Transform ChaseTarget => IsChasing ? player : null;

    void Awake()
    {
        movement = GetComponent<Movement>();
        baseWalkSpeed = movement != null ? movement.speed : 5f;
        staminaComponent = GetComponent<StaminaComponent>();
        EnsureValidStaminaSetup();
        PlayerController.OnPlayerEnteredCupboard += HandlePlayerEnteredCupboard;
        GameController.OnNoiseEmitted += HandlePlayerNoise;

        patrolBehaviour = new PatrolBehaviour(
            movement,
            transform,
            waitAtEndTime,
            movement.offset,
            SetCellPosition);
        chaseBehaviour = new ChaseBehaviour(
            movement,
            transform,
            movement.offset,
            searchDuration,
            lookAroundAngle,
            lookAroundSpeed,
            lostSightForwardAdvance,
            visionMask);

        state = EnemyState.Patrol;
    }

    void Start()
    {
        TryAssignPlayer();

        RefreshCellPosition();
    }

    void Update()
    {
        float deltaTime = Time.deltaTime;

        if (player == null && EnemyController.CoopTargets == null)
            TryAssignPlayer();

        if (movement == null || patrolBehaviour == null || chaseBehaviour == null)
            return;

        if (stunTimer > 0f)
        {
            stunTimer -= deltaTime;
            isRunning = false;
            runBlockedByExhaustion = false;
            movement.speed = 0f;
            movement.moveToTarget = false;
            movement.rotateTowardsTarget = false;
            RefreshCellPosition();

            if (stunTimer <= 0f)
            {
                GetComponent<EnemyController>()?.animator?.SetBool("CanAnim", true);
                stunTimer = 0f;
            }
            return;
        }

        // Movement and attacks still tick each frame. Only throttle the sight tests.
        if (Time.time >= nextVision)
        {
            nextVision = Time.time + .1f;
            using (visionMarker.Auto())
            {
                if (EnemyController.CoopTargets != null) UpdateCoopDetection();
                else UpdateDetectionState(CanSeePlayer());
            }
        }

        bool runningWithStamina = state == EnemyState.Chase
            ? UpdateChaseMovement(deltaTime)
            : UpdatePatrolMovement(deltaTime);

        isRunning = runningWithStamina;

        if (state == EnemyState.Patrol)
            patrolBehaviour.Tick();

        RefreshCellPosition();
    }

    void OnDestroy()
    {
        PlayerController.OnPlayerEnteredCupboard -= HandlePlayerEnteredCupboard;
        GameController.OnNoiseEmitted -= HandlePlayerNoise;
        patrolBehaviour?.Dispose();
        chaseBehaviour?.Dispose();
    }

    private void RefreshCellPosition()
    {
        MazeCell current = MazeController.GetCellByPosition(transform.position);
        if (current != null)
            cellPosition = current;
    }

    private void SetCellPosition(MazeCell cell)
    {
        if (cell != null)
            cellPosition = cell;
    }

    private void EnsureValidStaminaSetup()
    {
        if (staminaComponent == null)
            return;

        if (staminaComponent.maxStamina <= 0f)
            staminaComponent.maxStamina = 100f;

        staminaComponent.SetStamina(staminaComponent.MaxStamina);
    }

    private void UpdateDetectionState(bool seesPlayer)
    {
        if (seesPlayer)
        {
            SetState(EnemyState.Chase);
            chaseBehaviour.OnPlayerSeen(player);
            sawPlayerLastFrame = true;
            return;
        }

        if (!sawPlayerLastFrame)
            return;

        if (!chaseBehaviour.IsPursuingCupboard)
            chaseBehaviour.OnPlayerLost(player);

        sawPlayerLastFrame = false;
    }

    private bool UpdateChaseMovement(float deltaTime)
    {
        bool wantsToRun = chaseBehaviour != null && chaseBehaviour.ShouldRun;
        bool canRun = wantsToRun;

        if (staminaComponent != null)
        {
            float resumeThreshold = Mathf.Clamp01(runResumeStaminaNormalized);

            if (runBlockedByExhaustion)
            {
                staminaComponent.Regenerate(deltaTime);
                if (staminaComponent.StaminaNormalized >= resumeThreshold)
                    runBlockedByExhaustion = false;

                canRun = false;
            }
            else if (wantsToRun)
            {
                canRun = staminaComponent.Consume(deltaTime);
                if (!canRun)
                {
                    runBlockedByExhaustion = true;
                    staminaComponent.Regenerate(deltaTime);
                }
            }
            else
            {
                staminaComponent.Regenerate(deltaTime);
                canRun = false;
            }
        }

        movement.speed = canRun ? CalculateEnemyRunSpeed() : baseWalkSpeed;

        bool chaseInProgress = chaseBehaviour.Tick();
        if (chaseInProgress)
            return canRun;

        SetState(EnemyState.Patrol);
        movement.speed = baseWalkSpeed;
        runBlockedByExhaustion = false;
        patrolBehaviour.ResetToClosestPoint();
        return false;
    }

    private bool UpdatePatrolMovement(float deltaTime)
    {
        staminaComponent?.Regenerate(deltaTime);
        movement.speed = baseWalkSpeed;
        if (staminaComponent != null && staminaComponent.StaminaNormalized >= Mathf.Clamp01(runResumeStaminaNormalized))
            runBlockedByExhaustion = false;
        return false;
    }

    private float CalculateEnemyRunSpeed()
    {
        return baseWalkSpeed * Mathf.Max(1f, runSpeedMultiplier);
    }

    public void OnCoopKnockdown(Transform fallen)
    {
        if (EnemyController.CoopTargets == null || chaseBehaviour == null || patrolBehaviour == null)
            return;

        // The active chase can retain a different target from the detection cache.
        // Clear both and select a living player again on the next update.
        AssignTarget(null);
        chaseBehaviour.ResetCoopPursuit();
        SetState(EnemyState.Patrol);
        patrolBehaviour.ResetToClosestPoint();

        findingCoopSurvivor = true;
        nextVision = nextCoopRetargetTime = 0f;
        sawPlayerLastFrame = false;
        movement.moveToTarget = false;
        movement.rotateTowardsTarget = false;
        GameController.gameController?.SetChaseMusic(false);
    }

    private void UpdateCoopDetection()
    {
        Transform[] targets = EnemyController.CoopTargets() ?? System.Array.Empty<Transform>();
        if (SelectVisibleCoopTarget(targets))
        {
            findingCoopSurvivor = false;
            UpdateDetectionState(true);
            return;
        }

        if (!findingCoopSurvivor)
        {
            UpdateDetectionState(false);
            return;
        }

        if (Time.time < nextCoopRetargetTime && player && System.Array.IndexOf(targets, player) >= 0)
            return;

        nextCoopRetargetTime = Time.time + CoopRetargetInterval;
        Transform nearest = null;
        float distance = float.PositiveInfinity;
        foreach (Transform candidate in targets)
        {
            if (!candidate || IsHidden(candidate)) continue;
            float d = (candidate.position - transform.position).sqrMagnitude;
            if (d < distance) { nearest = candidate; distance = d; }
        }

        AssignTarget(nearest);
        if (nearest)
        {
            SetState(EnemyState.Chase);
            chaseBehaviour.OnCoopSurvivorLocated(nearest);
        }
        else if (state == EnemyState.Chase)
        {
            SetState(EnemyState.Patrol);
            patrolBehaviour.ResetToClosestPoint();
        }
    }

    private bool SelectVisibleCoopTarget(Transform[] targets)
    {
        Transform original = player;
        Transform best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (Transform target in targets)
        {
            if (target == null) continue;
            player = target;
            playerController = target.GetComponent<PlayerController>();
            if (!CanSeePlayer()) continue;
            float distance = (target.position - transform.position).sqrMagnitude;
            if (distance < bestDistance) { best = target; bestDistance = distance; }
        }
        AssignTarget(best != null ? best : original);
        return best != null;
    }

    private void AssignTarget(Transform target)
    {
        player = target;
        playerController = target ? target.GetComponent<PlayerController>() : null;
        playerMovement = target ? target.GetComponent<PlayerMovement>() : null;
    }

    private static bool IsHidden(Transform target)
    {
        return target.TryGetComponent<PlayerController>(out var controller) && controller.IsHidden;
    }

    private bool CanSeePlayer()
    {
        if (player == null)
            return false;

        if (playerController != null && playerController.IsHidden)
            return false;

        return CanSeeWorldPosition(player.position + (player.GetComponent<CoopAvatar>() ? Vector3.up * 0.6f : Vector3.zero));
    }

    public bool CanSeeWorldPosition(Vector3 worldPosition)
    {
        GetVisionOriginAndForward(out Vector3 origin, out Vector3 forward);
        Vector3 toTarget = worldPosition - origin;

        float distance = toTarget.magnitude;
        if (distance > viewDistance || distance <= 0.001f)
            return false;

        float angle = Vector3.Angle(forward, toTarget);
        if (angle > viewAngle * 0.5f)
            return false;

        if (Physics.Raycast(origin, toTarget.normalized, out RaycastHit hit, distance, visionMask, QueryTriggerInteraction.Ignore))
            return hit.transform == player || hit.transform.IsChildOf(player);

        return EnemyController.CoopTargets != null && player && player.GetComponent<CoopAvatar>() != null;
    }

    private void TryAssignPlayer()
    {
        GameObject playerObj = null;

        if (PlayerController.playerController != null)
            playerObj = PlayerController.playerController.gameObject;

        if (playerObj == null)
            playerObj = GameObject.FindGameObjectWithTag("Player");

        if (playerObj != null)
        {
            player = playerObj.transform;
            playerController = playerObj.GetComponent<PlayerController>();
            playerMovement = playerObj.GetComponent<PlayerMovement>();
        }
    }

    private void HandlePlayerEnteredCupboard(Cupboard cupboard, bool enemyHadDirectVision)
    {
        if (cupboard == null || chaseBehaviour == null)
            return;

        if (!enemyHadDirectVision)
            return;

        SetState(EnemyState.Chase);
        sawPlayerLastFrame = false;
        chaseBehaviour.OnPlayerHiddenInCupboard(cupboard, player);
    }

    private void HandlePlayerNoise(Vector3 noisePosition, float hearingRange)
    {
        if (chaseBehaviour == null || findingCoopSurvivor)
            return;

        if (player == null && EnemyController.CoopTargets == null)
            TryAssignPlayer();

        if (playerController != null && playerController.IsHidden)
            return;

        if (CanSeePlayer())
            return;

        Vector3 flatDelta = noisePosition - transform.position;
        flatDelta.y = 0f;
        if (flatDelta.sqrMagnitude > hearingRange * hearingRange)
            return;

        SetState(EnemyState.Chase);
        sawPlayerLastFrame = false;
        chaseBehaviour.OnPlayerHeardNoise(noisePosition, player);
    }

    private void GetVisionOriginAndForward(out Vector3 origin, out Vector3 forward)
    {
        origin = eyePoint != null ? eyePoint.position : transform.position + Vector3.up * 1.5f;
        forward = eyePoint != null ? eyePoint.forward : transform.forward;
    }

    private void OnDrawGizmos()
    {
        if (!showVisionInScene)
            return;

        GetVisionOriginAndForward(out Vector3 origin, out Vector3 forward);

        float halfAngle = viewAngle * 0.5f;
        Vector3 left = Quaternion.AngleAxis(-halfAngle, Vector3.up) * forward;
        Vector3 right = Quaternion.AngleAxis(halfAngle, Vector3.up) * forward;

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.9f);
        Gizmos.DrawLine(origin, origin + left.normalized * viewDistance);
        Gizmos.DrawLine(origin, origin + right.normalized * viewDistance);

        const int segments = 24;
        Vector3 prev = origin + (Quaternion.AngleAxis(-halfAngle, Vector3.up) * forward).normalized * viewDistance;
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            float angle = Mathf.Lerp(-halfAngle, halfAngle, t);
            Vector3 dir = (Quaternion.AngleAxis(angle, Vector3.up) * forward).normalized;
            Vector3 next = origin + dir * viewDistance;
            Gizmos.DrawLine(prev, next);
            prev = next;
        }

        if (chaseBehaviour != null)
            chaseBehaviour.DrawDebugGizmos();
    }

    public void ApplyFlashlightStun(float duration)
    {
        if (duration <= 0f)
            return;

        stunTimer = Mathf.Max(stunTimer, duration);
        movement.speed = 0f;
        movement.moveToTarget = false;
        movement.rotateTowardsTarget = false;
        GetComponent<EnemyController>()?.animator?.SetTrigger("Flashed");
        GetComponent<EnemyController>()?.animator?.SetBool("CanAnim", false);
    }

    private void SetState(EnemyState newState)
    {
        if (state == newState)
            return;

        state = newState;
    }
}
