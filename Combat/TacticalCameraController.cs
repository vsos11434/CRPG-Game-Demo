using UnityEngine;

public class TacticalCameraController : MonoBehaviour
{
    public static TacticalCameraController Instance { get; private set; }

    [Header("跟随设置")]
    public float smoothTime = 0.2f;

    public Vector3 offset = new Vector3(0f, 0f, -10f);

    [Header("自由移动设置")]
    public float moveSpeed = 15f;

    private Transform targetToFollow;
    private Vector3 currentVelocity = Vector3.zero;
    private bool isFollowing = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        CombatEvent.OnActiveUnitSwitched += HandleUnitSwitched;
        EventManager.OnCameraFocusRequested += HandleCameraFocus;
    }

    private void OnDisable()
    {
        CombatEvent.OnActiveUnitSwitched -= HandleUnitSwitched;
        EventManager.OnCameraFocusRequested -= HandleCameraFocus;
    }

    private void HandleUnitSwitched(ActiveUnitSwitchContext context)
    {
        Unit newUnit = context.CurrentUnit;

        if (newUnit != null)
        {
            targetToFollow = newUnit.transform;
            isFollowing = true;
        }
    }

    private void HandleCameraFocus(int battleID)
    {
        Unit targetUnit = UnitRegistry.GetAvatarByBattleID(battleID);

        if (targetUnit != null)
        {
            targetToFollow = targetUnit.transform;
            isFollowing = true;

            Debug.Log($"[摄像机] 正在将镜头移至: {targetUnit.unitName}");
        }
        else
        {
            Debug.LogError($"[摄像机] 找不到 battleID 为 {battleID} 的目标！");
        }
    }

    private void LateUpdate()
    {
        Vector2 inputDir = PlayerInputManager.Instance.GetDirectionalInput();
        bool isShiftHeld = PlayerInputManager.Instance.IsShiftHeld();

        bool canMoveCamera = false;

        int leaderID = GlobalStateRegistry.PartyRoster.CurrentLeaderGlobalID;
        Unit leaderUnit = UnitRegistry.GetAvatar(leaderID);

        bool isLeaderInCombat = false;
        if (leaderUnit != null && TurnManager.Instance.RealBattleState.IsAllocated)
        {
            isLeaderInCombat = TurnManager.Instance.RealBattleState.IsInCombat(leaderUnit.battleID);
        }

        if (isLeaderInCombat)
        {
            canMoveCamera = true;
        }
        else
        {
            if (isShiftHeld) canMoveCamera = true;
        }

        if (canMoveCamera && inputDir.sqrMagnitude > 0.01f)
        {
            isFollowing = false;
            Vector3 moveDelta = new Vector3(inputDir.x, inputDir.y, 0f) * moveSpeed * Time.deltaTime;
            transform.position += moveDelta;
        }

        if (isFollowing && targetToFollow != null)
        {
            Vector3 targetPosition = targetToFollow.position + offset;
            transform.position = Vector3.SmoothDamp(
                transform.position,
                targetPosition,
                ref currentVelocity,
                smoothTime
            );
        }
    }
}