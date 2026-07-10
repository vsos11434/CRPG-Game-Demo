using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(SortingGroup))]
public class UnitPresentation : MonoBehaviour
{
    private Animator anim;
    private Unit unit; private SortingGroup sortingGroup;

    public Sprite turnOrderPortrait;
    public Color factionColor;

    [Header("美术设置")]
    public float visualOffsetY = -0.25f;

    [Header("渲染层级配置 (解耦字符串)")]
    [Tooltip("按逻辑高度(0,1,2...)顺序填入对应的Sorting Layer名称")]
    public string[] floorSortingLayers = new string[] { "Floor0", "Floor1", "Floor2" }; public string airborneSortingLayer = "Airborne";

    public int corpseSortingOrder = 1; private int defaultSortingOrder;
    private string cachedBaseLayer; private bool isAirborne = false;

    public event Action<AnimEventType> OnAnimEventTriggered;

    public void TriggerAnimationEvent(int eventTypeInt)
    {
        AnimEventType eventType = (AnimEventType)eventTypeInt;
        OnAnimEventTriggered?.Invoke(eventType);
    }

    private void Awake()
    {
        anim = GetComponent<Animator>();
        unit = GetComponent<Unit>();
        sortingGroup = GetComponent<SortingGroup>();
        defaultSortingOrder = sortingGroup.sortingOrder;
    }

    private void OnEnable()
    {
        CombatEvent.OnCombatStarted += HandleCombatStarted;
        CombatEvent.OnCombatEnded += HandleCombatEnded;

        CombatEvent.OnAddUnitToOngoingCombat += HandleAddUnitToOngoingCombat;
    }

    private void OnDisable()
    {
        CombatEvent.OnCombatStarted -= HandleCombatStarted;
        CombatEvent.OnCombatEnded -= HandleCombatEnded;

        CombatEvent.OnAddUnitToOngoingCombat -= HandleAddUnitToOngoingCombat;
    }

    public void HandleAddUnitToOngoingCombat(int battleID)
    {
        if (battleID != unit.battleID) return;
        if (TurnManager.Instance.RealBattleState.IsInCombat(battleID))
        {
            SetCombatState(true);
        }
    }

    private void HandleCombatStarted()
    {
        if (!(TurnManager.Instance.currentState == GameState.Combat) ||
    (TurnManager.Instance.currentState == GameState.Combat &&
    !TurnManager.Instance.RealBattleState.IsInCombat(unit.GetStateRef().battleID)))
        {
            return;
        }
        SetCombatState(true);
    }

    private void HandleCombatEnded()
    {
        SetCombatState(false);
    }

    private void Start()
    {
    }

    private void OnDestroy()
    {
    }

    public void SetSortingLayerByFloor(int floorHeight)
    {
        if (floorHeight >= 0 && floorHeight < floorSortingLayers.Length)
        {
            cachedBaseLayer = floorSortingLayers[floorHeight];

            if (!isAirborne)
            {
                sortingGroup.sortingLayerName = cachedBaseLayer;
            }
        }
        else
        {
            Debug.LogWarning($"【渲染警告】楼层 {floorHeight} 超出了配置映射表的范围！");
        }
    }

    public void SetAirborneState(bool flying)
    {
        isAirborne = flying;
        if (flying)
        {
            if (string.IsNullOrEmpty(cachedBaseLayer)) cachedBaseLayer = sortingGroup.sortingLayerName;
            sortingGroup.sortingLayerName = airborneSortingLayer;
        }
        else
        {
            if (!string.IsNullOrEmpty(cachedBaseLayer))
            {
                sortingGroup.sortingLayerName = cachedBaseLayer;
            }
        }
    }

    public void SetCorpseSortingOrder(bool isDead)
    {
        if (isDead)
        {
            sortingGroup.sortingOrder = corpseSortingOrder;
        }
        else
        {
            sortingGroup.sortingOrder = defaultSortingOrder;
        }
    }

    public void SetPhysicsEnabled(bool isEnabled)
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = isEnabled;
    }

    public void SetCombatState(bool isCombat)
    {
        if (isCombat)
        {
            anim.SetTrigger("EnterCombat");
            anim.ResetTrigger("ExitCombat");
        }
        else
        {
            anim.SetTrigger("ExitCombat");
            anim.ResetTrigger("EnterCombat");
        }
    }

    public void PlayAttackAnimation(Vector2 direction)
    {
        anim.SetTrigger("TriggerAttack");
    }

    public void PlayAttackAnimation()
    {
        anim.SetTrigger("TriggerAttack");
    }

    public void PlayGetUpAnimation()
    {
        anim.SetTrigger("TriggerGetUp");
    }

    public void PlayKnockedDownAnimation()
    {
        anim.SetTrigger("TriggerDie");
    }

    public void PlayClimbAnimation()
    {
        anim.SetTrigger("TriggerClimb");
    }

    public void PlayClimbToTopAnimation()
    {
        anim.SetTrigger("TriggerClimbToTop");
    }

    public void PlayEndClimbAnimation()
    {
        anim.SetTrigger("TriggerEndClimb");
    }

    public void PlayDeathAnimation()
    {
        anim.SetTrigger("TriggerDie");
    }

    public void PlayPushAnimation(Vector2Int pushDirection)
    {
        anim.SetTrigger("TriggerPush");
    }

    public void PlayPushAnimation()
    {
        anim.SetTrigger("TriggerPush");
    }

    public void SetHitState(bool isHit)
    {
        anim.SetBool("IsHit", isHit);
    }

    public void SetWalkingState(bool isWalking)
    {
        anim.SetBool("IsWalking", isWalking);
    }

    public void PlayShieldBashAnimation()
    {
        anim.SetTrigger("TriggerShieldBash");
    }

    public void PlayJumpAnimation()
    {
        anim.SetTrigger("TriggerJump");
    }

    public void PlayDodgeAnimation()
    {
        anim.SetTrigger("TriggerDodge");
    }

    [Header("闪避设置")]
    public float dodgeDistance = 0.5f;

    private IEnumerator DoDodge()
    {
        float lookX = anim.GetFloat("InputX");
        float lookY = anim.GetFloat("InputY");
        Vector3 facingDir = new Vector3(lookX, lookY, 0).normalized;

        Vector3 startPos = transform.position;
        Vector3 targetBackPos = startPos - facingDir * dodgeDistance;
        PlayDodgeAnimation();

        bool hasStandFirm = false;
        Action<AnimEventType> onAnimEvent = (eventType) =>
        {
            if (eventType == AnimEventType.DodgeStandFirm) hasStandFirm = true;
        };
        OnAnimEventTriggered += onAnimEvent;

        while (!hasStandFirm)
        {
            transform.position = Vector3.MoveTowards(transform.position, targetBackPos, Time.deltaTime * 5f);
            yield return null;
        }

        OnAnimEventTriggered -= onAnimEvent;

        transform.position = targetBackPos;

        yield return new WaitForEndOfFrame();
        float remainingTime = anim.GetCurrentAnimatorStateInfo(0).length;
        if (anim.GetCurrentAnimatorStateInfo(0).normalizedTime < 1.0f)
        {
            remainingTime = (1.0f - (anim.GetCurrentAnimatorStateInfo(0).normalizedTime % 1.0f)) * remainingTime;
        }

        float elapsed = 0f;
        Vector3 backFromPos = transform.position;

        while (elapsed < remainingTime)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / remainingTime;
            transform.position = Vector3.Lerp(backFromPos, startPos, t);
            yield return null;
        }

        transform.position = startPos;
    }

    public void SetParryingState(bool isParrying)
    {
        anim.SetBool("isParrying", isParrying);
    }

    public float ParryDuration = 0.5f;

    private IEnumerator DoParry()
    {
        SetParryingState(true);
        yield return new WaitForSeconds(ParryDuration);
        SetParryingState(false);
    }

    public void FaceDirection(Vector3 direction)
    {
        if (anim != null)
        {
            anim.SetFloat("InputX", direction.x);
            anim.SetFloat("InputY", direction.y);
        }

        EnemyVisionProfile visionProfile = GetComponent<EnemyVisionProfile>();
        if (visionProfile != null)
        {
            visionProfile.UpdateFaceDirectionFromVector(new Vector2(direction.x, direction.y));
        }
    }

    public IEnumerator SmoothLookAt(Vector3 targetDir, Action onComplete = null)
    {
        Vector2 targetDir2D = new Vector2(targetDir.x, targetDir.y).normalized;

        if (targetDir2D.sqrMagnitude < 0.01f) yield break;

        SetDefaultState();

        float currentX = anim.GetFloat("InputX");
        float currentY = anim.GetFloat("InputY");
        Vector2 currentDir2D = new Vector2(currentX, currentY);

        if (currentDir2D.sqrMagnitude < 0.01f)
        {
            currentDir2D = Vector2.down;
        }
        else
        {
            currentDir2D.Normalize();
        }

        float dot = Vector2.Dot(currentDir2D, targetDir2D);

        if (dot < -0.5f)
        {
            FaceDirection(new Vector3(0, -1, 0));
            yield return new WaitForSeconds(0.1f);
        }

        Vector2 snappedDir;
        if (Mathf.Abs(targetDir2D.x) > Mathf.Abs(targetDir2D.y))
        {
            snappedDir = new Vector2(Mathf.Sign(targetDir2D.x), 0);
        }
        else
        {
            snappedDir = new Vector2(0, Mathf.Sign(targetDir2D.y));
        }

        FaceDirection(new Vector3(snappedDir.x, snappedDir.y, 0));

        onComplete?.Invoke();
    }

    public void PauseAnimation()
    {
        if (anim != null)
        {
            anim.speed = 0f;
        }
    }

    public void ResumeAnimation()
    {
        if (anim != null)
        {
            anim.speed = 1f;
        }
    }

    private float savedWalkPhase = 0f;

    public void StopWalkingAndSavePhase()
    {
        AnimatorStateInfo stateInfo = anim.GetCurrentAnimatorStateInfo(0);

        if (stateInfo.IsName("BattleMoving"))
        {
            savedWalkPhase = stateInfo.normalizedTime % 1f;
        }

        anim.SetBool("IsWalking", false);
    }

    public void ResumeWalkingFromSavedPhase()
    {
        if (anim.GetBool("IsWalking")) return;

        anim.SetBool("IsWalking", true);

        anim.Play("BattleMoving", 0, savedWalkPhase);
    }

    [Header("受击设置")]
    public float hitDuration = 0.25f;

    public float hitRecovery = 0.25f;

    public IEnumerator PlayGetHitAnimation()
    {
        SetHitState(true);

        yield return new WaitForSeconds(hitDuration);

        SetHitState(false);

        yield return new WaitForSeconds(hitRecovery);
    }

    public IEnumerator HandleDamageImpact(DamageIntent intent)
    {
        if (intent.IsEvaded)
        {
            yield return StartCoroutine(DoDodge());
            yield break;
        }
        else if (intent.IsFullyVetoed)
        {
            yield return StartCoroutine(DoParry());
            yield break;
        }

        if (!intent.IsFullyVetoed && intent.FinalDamageBundle.GetTotalDamage() > 0)
        {
            Unit sourceAvatar = UnitRegistry.GetAvatarByBattleID(intent.DirectSourceID);

            DamageEventContext dmgEventCtx = new DamageEventContext
            {
                Target = this.unit,
                Source = sourceAvatar,
                FinalDamage = intent.FinalDamageBundle,
                IsCritical = intent.IsCritical
            };
            CombatEvent.TriggerUnitTookDamage(dmgEventCtx);

            if (!intent.IsLethal)
            {
                if (intent.IsGlance)
                {
                    yield return StartCoroutine(DoParry());
                }
                else
                {
                    yield return StartCoroutine(PlayGetHitAnimation());
                }
            }
            else
            {
                Debug.LogWarning($"<color=red>[Death Notice]</color> {unit.name} 被击杀！");

                if (unit.GetStateRef().faction == UnitFaction.PlayerParty)
                {
                    PlayKnockedDownAnimation();
                }
                else
                {
                    PlayDeathAnimation();
                }

                SetCorpseSortingOrder(true);
                SetPhysicsEnabled(false);

                DeathEventContext deathCtx = new DeathEventContext
                (
                    TurnManager.Instance.RealBattleState,
                    unit.GetStateRef().battleID,
                    intent.RootSourceID
                );
                CombatEvent.TriggerUnitDied(deathCtx);

                yield return StartCoroutine(WaitCurrentAnimationFinish());
            }
        }
    }

    private IEnumerator WaitCurrentAnimationFinish()
    {
        yield return null;

        AnimatorStateInfo stateInfo = anim.GetCurrentAnimatorStateInfo(0);

        yield return new WaitForSeconds(stateInfo.length);
    }

    public void HandleHealIntent(HealIntent intent)
    {
        if (intent.Outcome != HealOutcome.Healed || intent.FinalHealAmount <= 0)
        {
            return;
        }

        Unit sourceAvatar = UnitRegistry.GetAvatarByBattleID(intent.SourceID);

        HealEventContext healEventCtx = new HealEventContext
        {
            Context = TurnManager.Instance.RealBattleState,
            Target = this.unit,
            SourceID = intent.SourceID,
            HealAmount = intent.FinalHealAmount
        };

        CombatEvent.TriggerUnitHealed(healEventCtx);

        if (intent.IsReviving)
        {
            Debug.Log($"<color=green>[Revive Notice]</color> {unit.name} 被 {sourceAvatar?.name ?? "未知来源"} 复活了！");

            PlayGetUpAnimation();

            SetCorpseSortingOrder(false);
            SetPhysicsEnabled(true);
        }
        else
        {
        }
    }

    public void SetDefaultState()
    {
        if (anim == null) return;

        foreach (AnimatorControllerParameter param in anim.parameters)
        {
            switch (param.type)
            {
                case AnimatorControllerParameterType.Trigger:
                    anim.ResetTrigger(param.nameHash); break;

                case AnimatorControllerParameterType.Bool:
                    anim.SetBool(param.nameHash, false);
                    break;
            }
        }

        anim.speed = 1f;
    }

    public IEnumerator FadeOutAndRemoveCorpse(float delay = 0f, float fadeDuration = 1f)
    {
        yield return new WaitForSeconds(delay);

        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();

        float elapsedTime = 0f;
        while (elapsedTime < fadeDuration)
        {
            elapsedTime += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsedTime / fadeDuration);

            foreach (var sr in renderers)
            {
                Color c = sr.color;
                c.a = alpha;
                sr.color = c;
            }

            yield return null;
        }

        gameObject.SetActive(false);

        Destroy(gameObject);
    }
}