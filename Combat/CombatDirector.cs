using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CombatDirector : MonoBehaviour
{
    public static CombatDirector Instance { get; private set; }

    [Header("演出节奏配置")]
    public float smoothTurnTime = 0.2f; public float hitRecoveryTime = 0.5f;

    [Header("视觉预制体")]
    public Transform projectilePrefab;

    public Transform itemPopupPrefab;

    private Queue<IEnumerator> MainSequenceQueue = new Queue<IEnumerator>();
    private Queue<IEnumerator> AuxsequenceQueue = new Queue<IEnumerator>();

    private bool _isMainSequencePlaying;
    private bool _isAuxSequencePlaying;
    public bool IsPlayingSequence => _isMainSequencePlaying || _isAuxSequencePlaying;

    public enum SequenceChoice
    {
        Main = 0,
        Aux = 1
    }

    public void HaltAllDirecting()
    {
        UnityEngine.Debug.Log("<color=yellow>[CombatDirector] 收到世界重启指令，导演立刻喊咔！</color>");

        StopAllCoroutines();

        MainSequenceQueue.Clear();
        AuxsequenceQueue.Clear();

        _isMainSequencePlaying = false;
        _isAuxSequencePlaying = false;

        UpdateSystemBusyState();
    }

    private void EnqueueSequence(SequenceChoice choice, IEnumerator sequence)
    {
        switch (choice)
        {
            case SequenceChoice.Main:
                MainSequenceQueue.Enqueue(sequence);
                break;

            case SequenceChoice.Aux:
                AuxsequenceQueue.Enqueue(sequence);
                break;
        }
        TryPlayNextSequence(choice);
    }

    private void TryPlayNextSequence(SequenceChoice choice)
    {
        switch (choice)
        {
            case SequenceChoice.Main:
                if (!_isMainSequencePlaying && MainSequenceQueue.Count > 0)
                {
                    _isMainSequencePlaying = true;
                    StartCoroutine(SequenceRunner(choice, MainSequenceQueue.Dequeue()));
                }
                break;

            case SequenceChoice.Aux:
                if (!_isAuxSequencePlaying && AuxsequenceQueue.Count > 0)
                {
                    _isAuxSequencePlaying = true;
                    StartCoroutine(SequenceRunner(choice, AuxsequenceQueue.Dequeue()));
                }
                break;
        }
    }

    private IEnumerator SequenceRunner(SequenceChoice choice, IEnumerator sequence)
    {
        UpdateSystemBusyState();

        yield return StartCoroutine(sequence);

        switch (choice)
        {
            case SequenceChoice.Main:
                _isMainSequencePlaying = false;
                break;

            case SequenceChoice.Aux:
                _isAuxSequencePlaying = false;
                break;
        }

        TryPlayNextSequence(choice);

        UpdateSystemBusyState();
    }

    private void UpdateSystemBusyState()
    {
        EventManager.TriggerSystemBusyStateChanged(IsPlayingSequence);
    }

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void RequestConsumeSequence(SequenceChoice choice, Unit consumer, ItemInstance item)
    {
        if (consumer != null && item != null)
        {
            EnqueueSequence(choice, ExecuteConsumeSequence(consumer, item));
        }
    }

    private IEnumerator ExecuteConsumeSequence(Unit consumer, ItemInstance item)
    {
        Sprite icon = null;
        if (item != null)
        {
            icon = item.Icon;
        }

        if (itemPopupPrefab != null)
        {
            Vector3 spawnPos = consumer.transform.position + Vector3.up * 1.2f;
            bool isFinished = false;

            Transform popupObj = Instantiate(itemPopupPrefab, spawnPos, Quaternion.identity);
            ItemPopupVisual visual = popupObj.GetComponent<ItemPopupVisual>();

            visual.Setup(icon, () => { isFinished = true; });

            while (!isFinished) yield return null;
        }
    }

    public void RequestHelpSequence(SequenceChoice choice, Unit helper, Unit helpee, ItemInstance item = null)
    {
        if (helper == null || helpee == null)
        {
            return;
        }
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(helper, helpee.transform.position - helper.transform.position));
        EnqueueSequence(choice, ExecuteHelpSequence(helper, helpee, item));
    }

    public void RequestSmoothTurnSequence(SequenceChoice choice, Unit unit, Vector3 dir)
    {
        if (unit == null) return;
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(unit, dir));
    }

    private IEnumerator ExecuteSmoothTurnSequence(Unit unit, Vector3 dir)
    {
        yield return StartCoroutine(unit.Presentation.SmoothLookAt(dir));
    }

    private IEnumerator ExecuteHelpSequence(Unit helper, Unit helpee = null, ItemInstance item = null)
    {
        CharacterAppearanceManager sourceAppearance = helper.GetComponent<CharacterAppearanceManager>();

        if (sourceAppearance != null)
        {
            sourceAppearance.SetSlotVisibilityTemp(EquipmentSlotIndex.MAIN_HAND, false);
        }

        helper.Presentation.PlayAttackAnimation();

        if (item != null)
        {
            yield return StartCoroutine(ExecuteConsumeSequence(helpee, item));
        }
        else
        {
            yield return new WaitForSeconds(0.5f);
        }

        if (sourceAppearance != null)
        {
            sourceAppearance.SetSlotVisibilityTemp(EquipmentSlotIndex.MAIN_HAND, true);
        }
    }

    public void RequestDipSurfaceSequence(SequenceChoice choice, Unit unit, Node2D node, SurfaceType surfaceType)
    {
        if (unit == null || node == null) return;
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(unit, node.worldPosition - unit.transform.position));
        EnqueueSequence(choice, ExecuteDipSurfaceSequence(unit, surfaceType));
    }

    private IEnumerator ExecuteDipSurfaceSequence(Unit unit, SurfaceType surfaceType)
    {
        yield return null;
    }

    public void RequestDipItemSequence(SequenceChoice choice, Unit unit, ItemInstance item)
    {
        if (unit == null || item == null) return;
        EnqueueSequence(choice, ExecuteDipItemSequence(unit, item));
    }

    private IEnumerator ExecuteDipItemSequence(Unit unit, ItemInstance item)
    {
        Sprite icon = null;
        if (item != null)
        {
            icon = item.Icon;
        }

        if (itemPopupPrefab != null)
        {
            Vector3 spawnPos = unit.transform.position + Vector3.up * 1.2f;
            bool isFinished = false;

            Transform popupObj = Instantiate(itemPopupPrefab, spawnPos, Quaternion.identity);
            ItemPopupVisual visual = popupObj.GetComponent<ItemPopupVisual>();

            visual.Setup(icon, () => { isFinished = true; });

            while (!isFinished) yield return null;
        }
    }

    public void RequestShieldBashSequence(SequenceChoice choice, Unit attacker, Node2D targetNode)
    {
        if (attacker == null || targetNode == null)
        {
            return;
        }
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(attacker, targetNode.worldPosition - attacker.transform.position));
        EnqueueSequence(choice, ExecuteShieldBashSequence(attacker));
    }

    private IEnumerator ExecuteShieldBashSequence(Unit attacker)
    {
        attacker.Presentation.PlayShieldBashAnimation();

        yield return new WaitForSeconds(0.5f);
    }

    public void RequestJumpSequence(SequenceChoice choice, Unit jumper, Node2D targetNode)
    {
        if (jumper == null || targetNode == null)
        {
            return;
        }
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(jumper, targetNode.worldPosition - jumper.transform.position));
        EnqueueSequence(choice, ExecuteJumpSequence(jumper, targetNode));
    }

    private IEnumerator ExecuteJumpSequence(Unit jumper, Node2D targetNode)
    {
        jumper.Presentation.PlayJumpAnimation();
        yield return new WaitForSeconds(0.1f);
        Vector3 startPosition = jumper.transform.position;
        Vector3 endPosition = targetNode.worldPosition + new Vector3(0, jumper.Presentation.visualOffsetY, 0);

        jumper.Presentation.SetAirborneState(true);

        yield return StartCoroutine(ForceParabolicFlight(jumper.transform, startPosition, endPosition, 0.5f));

        jumper.Presentation.SetAirborneState(false);

        jumper.Presentation.SetSortingLayerByFloor(targetNode.floorHeight);
    }

    private IEnumerator ForceSlide(Transform target, Vector3 start, Vector3 end, float duration)
    {
        float elapsed = 0;
        while (elapsed < duration)
        {
            target.position = Vector3.Lerp(start, end, elapsed / duration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        target.position = end;
    }

    private IEnumerator ForceParabolicFlight(Transform target, Vector3 start, Vector3 end, float duration, float arcHeight = 1.0f)
    {
        float elapsed = 0;
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            Vector3 midPoint = (start + end) / 2;
            midPoint.y += arcHeight;

            Vector3 m1 = Vector3.Lerp(start, midPoint, t);
            Vector3 m2 = Vector3.Lerp(midPoint, end, t);
            target.position = Vector3.Lerp(m1, m2, t);

            elapsed += Time.deltaTime;
            yield return null;
        }
        target.position = end;
    }

    public void RequestSpellCastSequence(SequenceChoice choice, Unit caster, Node2D targetNode)
    {
        if (caster == null || targetNode == null)
        {
            return;
        }
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(caster, targetNode.worldPosition - caster.transform.position));
        EnqueueSequence(choice, ExecuteSpellCastSequence(caster, targetNode));
    }

    private IEnumerator ExecuteSpellCastSequence(Unit caster, Node2D targetNode)
    {
        Vector3 dir = (targetNode.worldPosition - caster.transform.position).normalized;
        caster.Presentation.PlayAttackAnimation(dir);

        yield return new WaitForSeconds(0.5f);
    }

    public void RequestGroupGetUpSequence(SequenceChoice choice, List<Unit> units)
    {
        if (units == null || units.Count == 0) return;
        EnqueueSequence(choice, ExecuteGetUpSequence(units));
    }

    private IEnumerator ExecuteGetUpSequence(List<Unit> units)
    {
        foreach (Unit unit in units)
        {
            unit.Presentation.PlayGetUpAnimation();
        }

        yield return new WaitForSeconds(0.5f);
    }

    public void RequestAttackWindupSequence(SequenceChoice choice, Unit attacker, Node2D targetNode)
    {
        if (attacker == null || targetNode == null) return;
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(attacker, targetNode.worldPosition - attacker.transform.position));
        EnqueueSequence(choice, ExecuteAttackWindup(attacker, targetNode));
    }

    private IEnumerator ExecuteAttackWindup(Unit attacker, Node2D targetNode)
    {
        attacker.Presentation.PlayAttackAnimation();

        attacker.GetComponentInChildren<Animator>().Update(0f);

        attacker.Presentation.PauseAnimation();

        yield return null;
    }

    public void RequestCompleteAttackSequence(SequenceChoice choice, Unit attacker, AnimEventType type = AnimEventType.MeleeHit)
    {
        if (attacker == null) return;
        EnqueueSequence(choice, ExecuteCompleteAttack(attacker, type));
    }

    private IEnumerator ExecuteCompleteAttack(Unit attacker, AnimEventType type)
    {
        UnityEngine.Debug.Log($"<color=#00FF00>[CombatDirector] 1. 开始执行 ExecuteCompleteAttack 协程！角色: {attacker.unitName}</color>");

        attacker.Presentation.SetDefaultState();

        bool hasHit = false;

        Action<AnimEventType> onAnimEvent = (eventType) =>
{
    UnityEngine.Debug.Log($"[CombatDirector] 收到动画派发事件: {eventType}");
    if (eventType == type)
    {
        hasHit = true;
        UnityEngine.Debug.Log($"<color=#00FF00>[CombatDirector] 2. 成功捕获目标事件 {type}！跳出等待。</color>");
    }
};

        attacker.Presentation.OnAnimEventTriggered += onAnimEvent;

        float timeout = 1.0f; float timer = 0f;

        UnityEngine.Debug.Log("[CombatDirector] 3. 开始挂起协程，等待动画打点...");

        while (!hasHit && timer < timeout)
        {
            timer += Time.deltaTime;
            yield return null;
        }

        attacker.Presentation.OnAnimEventTriggered -= onAnimEvent;

        if (timer >= timeout)
        {
            UnityEngine.Debug.LogError($"<color=red><b>[CombatDirector] 致命超时！等了 {timeout} 秒都没等来 {type} 事件！强制中断挂起，挽救战斗管线！</b></color>");
        }

        UnityEngine.Debug.Log("[CombatDirector] 4. 事件达成(或防卡死放行)，补偿等待 3 帧...");
        yield return null;
        yield return null;
        yield return null;

        if (type == AnimEventType.ShootArrow)
        {
            yield return new WaitForSeconds(0.5f);
        }

        UnityEngine.Debug.Log($"<color=#00FFFF>[CombatDirector] 5. ExecuteCompleteAttack 协程彻底结束！放行队列！</color>");
    }

    public void RequestShieldBashWindupSequence(SequenceChoice choice, Unit attacker, Node2D targetNode)
    {
        if (attacker == null || targetNode == null) return;
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(attacker, targetNode.worldPosition - attacker.transform.position));
        EnqueueSequence(choice, ExecuteShieldBashWindup(attacker, targetNode));
    }

    private IEnumerator ExecuteShieldBashWindup(Unit attacker, Node2D targetNode)
    {
        attacker.Presentation.PlayShieldBashAnimation();

        attacker.GetComponentInChildren<Animator>().Update(0f);

        attacker.Presentation.PauseAnimation();

        yield return null;
    }

    public void RequestCompleteShieldBashSequence(SequenceChoice choice, Unit attacker, AnimEventType type = AnimEventType.MeleeHit)
    {
        if (attacker == null) return;
        EnqueueSequence(choice, ExecuteCompleteShieldBash(attacker, type));
    }

    private IEnumerator ExecuteCompleteShieldBash(Unit attacker, AnimEventType type)
    {
        UnityEngine.Debug.Log($"<color=#00FF00>[CombatDirector] 1. 开始执行 ExecuteCompleteShieldBash 协程！角色: {attacker.unitName}</color>");

        attacker.Presentation.SetDefaultState();

        bool hasHit = false;

        Action<AnimEventType> onAnimEvent = (eventType) =>
{
    UnityEngine.Debug.Log($"[CombatDirector] 收到动画派发事件: {eventType}");
    if (eventType == type)
    {
        hasHit = true;
        UnityEngine.Debug.Log($"<color=#00FF00>[CombatDirector] 2. 成功捕获目标事件 {type}！跳出等待。</color>");
    }
};

        attacker.Presentation.OnAnimEventTriggered += onAnimEvent;

        float timeout = 2.0f; float timer = 0f;

        UnityEngine.Debug.Log("[CombatDirector] 3. 开始挂起协程，等待动画打点...");

        while (!hasHit && timer < timeout)
        {
            timer += Time.deltaTime;
            yield return null;
        }

        attacker.Presentation.OnAnimEventTriggered -= onAnimEvent;

        if (timer >= timeout)
        {
            UnityEngine.Debug.LogError($"<color=red><b>[CombatDirector] 致命超时！等了 {timeout} 秒都没等来 {type} 事件！强制中断挂起，挽救战斗管线！</b></color>");
        }

        UnityEngine.Debug.Log("[CombatDirector] 4. 事件达成(或防卡死放行)，补偿等待 3 帧...");
        yield return null;
        yield return null;
        yield return null;

        UnityEngine.Debug.Log($"<color=#00FFFF>[CombatDirector] 5. ExecuteCompleteAttack 协程彻底结束！放行队列！</color>");
    }

    public void RequestOneStepMove(SequenceChoice choice, Unit mover, Node2D targetNode)
    {
        if (mover == null || targetNode == null) return;
        EnqueueSequence(choice, ExecuteOneStepMove(mover, targetNode));
    }

    public float moveSpeed = 5f;

    private IEnumerator ExecuteOneStepMove(Unit mover, Node2D targetNode)
    {
        if (mover == null || targetNode == null)
        {
            yield break;
        }

        mover.Presentation.ResumeWalkingFromSavedPhase();

        Vector3 targetPos = targetNode.worldPosition + new Vector3(0, mover.Presentation.visualOffsetY, 0);

        while (mover != null && Vector3.Distance(mover.transform.position, targetPos) > 0.001f)
        {
            mover.transform.position = Vector3.MoveTowards(
                mover.transform.position,
                targetPos,
                moveSpeed * Time.deltaTime
            );
            yield return null;
        }

        if (mover == null)
        {
            yield break;
        }

        mover.transform.position = targetPos;

        mover.Presentation.StopWalkingAndSavePhase();
    }

    public void RequestGroupHitSequence(SequenceChoice choice, List<DamageIntent> intents)
    {
        if (intents == null || intents.Count == 0) return;
        EnqueueSequence(choice, ExecuteGroupHitSequence(intents));
    }

    private IEnumerator ExecuteGroupHitSequence(List<DamageIntent> intents)
    {
        List<Coroutine> impactCoroutines = new List<Coroutine>();

        foreach (DamageIntent intent in intents)
        {
            Unit unit = UnitRegistry.GetAvatarByBattleID(intent.TargetID);
            Coroutine routine = StartCoroutine(unit?.Presentation.HandleDamageImpact(intent));
            impactCoroutines.Add(routine);
        }

        foreach (Coroutine c in impactCoroutines)
        {
            yield return c;
        }
    }

    public void RequestLadderClimbSequence(SequenceChoice choice, Unit climber, Node2D targetNode)
    {
        if (climber == null || targetNode == null) return;
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(climber, targetNode.worldPosition - climber.transform.position));
        EnqueueSequence(choice, ExecuteLadderClimbSequence(climber, targetNode));
    }

    public float climbSpeed = 2.0f;

    private IEnumerator ExecuteLadderClimbSequence(Unit climber, Node2D targetNode)
    {
        Vector3 sourcePos = climber.transform.position;
        Vector3 targetPos = targetNode.worldPosition + new Vector3(0, climber.Presentation.visualOffsetY, 0);

        bool isGoingUp = targetPos.y > sourcePos.y;

        if (isGoingUp)
        {
            climber.Presentation.SetSortingLayerByFloor(targetNode.floorHeight);

            Vector3 edgePos = targetPos + Vector3.down * 1.0f;
            float climbDist = Vector3.Distance(sourcePos, edgePos);
            float climbDuration = Mathf.Max(0.1f, climbDist / climbSpeed);

            climber.Presentation.PlayClimbAnimation();

            Vector3 currentPos = climber.transform.position;
            float timer = 0;
            while (timer < climbDuration)
            {
                timer += Time.deltaTime;
                climber.transform.position = Vector3.Lerp(currentPos, edgePos, timer / climbDuration);
                yield return null;
            }
            climber.transform.position = edgePos;

            climber.Presentation.PlayClimbToTopAnimation();
            yield return new WaitForSeconds(0.1f);

            climber.Presentation.SetWalkingState(true);
            climber.Presentation.PlayEndClimbAnimation();

            timer = 0;
            float stepTime = 0.5f;
            while (timer < stepTime)
            {
                timer += Time.deltaTime;
                climber.transform.position = Vector3.Lerp(edgePos, targetPos, timer / stepTime);
                yield return null;
            }
            climber.transform.position = targetPos;
            climber.Presentation.SetWalkingState(false);
        }
        else
        {
            Vector3 edgePos = sourcePos + Vector3.down * 1.0f;

            yield return StartCoroutine(climber.Presentation.SmoothLookAt(Vector3.down));
            climber.Presentation.SetWalkingState(true);

            Vector3 currentPos = climber.transform.position;
            float timer = 0;
            float stepDownTime = 0.4f; while (timer < stepDownTime)
            {
                timer += Time.deltaTime;
                climber.transform.position = Vector3.Lerp(currentPos, edgePos, timer / stepDownTime);
                yield return null;
            }
            climber.Presentation.SetWalkingState(false);

            climber.Presentation.PlayClimbToTopAnimation();
            yield return new WaitForSeconds(0.2f);

            climber.Presentation.PlayClimbAnimation();

            float climbDist = Vector3.Distance(edgePos, targetPos);
            float climbDuration = Mathf.Max(0.1f, climbDist / climbSpeed);

            timer = 0;
            while (timer < climbDuration)
            {
                timer += Time.deltaTime;
                climber.transform.position = Vector3.Lerp(edgePos, targetPos, timer / climbDuration);
                yield return null;
            }
            climber.transform.position = targetPos;

            climber.Presentation.SetSortingLayerByFloor(targetNode.floorHeight);
            climber.Presentation.PlayEndClimbAnimation();
            yield return new WaitForSeconds(0.2f);
        }
    }

    public void RequestOneStepForcedSlideSequence(SequenceChoice choice, Unit slider, Node2D targetNode)
    {
        if (slider == null || targetNode == null) return;
        EnqueueSequence(choice, ExecuteOneStepForcedSlideSequence(slider, targetNode));
    }

    private IEnumerator ExecuteOneStepForcedSlideSequence(Unit slider, Node2D targetNode)
    {
        slider.Presentation.SetHitState(true);

        Vector3 sourcePos = slider.transform.position;
        Vector3 targetPos = targetNode.worldPosition + new Vector3(0, slider.Presentation.visualOffsetY, 0);

        yield return StartCoroutine(ForceSlide(slider.transform, sourcePos, targetPos, 0.5f));

        slider.Presentation.SetHitState(false);
    }

    public void RequestOneStepFallSequence(SequenceChoice choice, Unit faller, Node2D targetNode)
    {
        if (faller == null || targetNode == null) return;
        EnqueueSequence(choice, ExecuteOneStepFallSequence(faller, targetNode));
    }

    private IEnumerator ExecuteOneStepFallSequence(Unit faller, Node2D targetNode)
    {
        Vector3 sourcePos = faller.transform.position;
        Vector3 targetPos = targetNode.worldPosition + new Vector3(0, faller.Presentation.visualOffsetY, 0);

        faller.Presentation.SetHitState(true);

        faller.Presentation.SetAirborneState(true);

        yield return StartCoroutine(ForceParabolicFlight(faller.transform, sourcePos, targetPos, 0.25f, 0.8f));

        faller.Presentation.SetAirborneState(false);

        faller.Presentation.SetHitState(false);
    }

    public void RequestPushSequence(SequenceChoice choice, Unit pusher, Node2D targetNode)
    {
        if (pusher == null || targetNode == null) return;
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(pusher, targetNode.worldPosition - pusher.transform.position));
        EnqueueSequence(choice, ExecutePushSequence(pusher, targetNode));
    }

    private IEnumerator ExecutePushSequence(Unit pusher, Node2D targetNodes)
    {
        pusher.Presentation.PlayPushAnimation();

        yield return new WaitForSeconds(0.1f);
    }

    public void RequestLightningStrikeSequence(SequenceChoice choice, Node2D targetNode, GameObject vfxPrefab, float vfxImpactDelay = 0f)
    {
        if (targetNode == null || vfxPrefab == null) return;
        EnqueueSequence(choice, ExecuteLightningStrikeSequence(targetNode, vfxPrefab, vfxImpactDelay));
    }

    private IEnumerator ExecuteLightningStrikeSequence(Node2D targetNode, GameObject vfxPrefab, float vfxImpactDelay = 0f)
    {
        GameObject vfxObj = Instantiate(vfxPrefab, targetNode.worldPosition, Quaternion.identity);

        LightningStrikeVFX lightning = vfxObj.GetComponent<LightningStrikeVFX>();
        if (lightning != null) lightning.SpawnLightning(targetNode);

        yield return new WaitForSeconds(vfxImpactDelay);
    }

    public void RequestThrowItemSequence(SequenceChoice choice, Unit thrower, ItemInstance item, Node2D targetNode)
    {
        if (thrower == null || item == null) return;
        EnqueueSequence(choice, ExecuteSmoothTurnSequence(thrower, targetNode.worldPosition - thrower.transform.position));
        EnqueueSequence(choice, ExecuteThrowItemSequence(thrower, item, targetNode));
    }

    private IEnumerator ExecuteThrowItemSequence(Unit thrower, ItemInstance item, Node2D targetNode)
    {
        if (projectilePrefab != null)
        {
            Vector3 targetPos = targetNode.worldPosition + new Vector3(0, thrower.Presentation.visualOffsetY, 0);
            Vector3 startPos = thrower.transform.position + Vector3.up * 1.2f;

            bool isFlying = true;

            Transform projObj = Instantiate(projectilePrefab, startPos, Quaternion.identity);
            ProjectileVisual projVis = projObj.GetComponent<ProjectileVisual>();

            Sprite icon = item.Icon;
            projVis.Setup(startPos, targetPos, icon, () => isFlying = false);

            while (isFlying) yield return null;
        }
    }

    public void RequestGroupHealSequence(SequenceChoice choice, List<HealIntent> intents)
    {
        if (intents == null || intents.Count == 0) return;
        EnqueueSequence(choice, ExecuteGroupHealSequence(intents));
    }

    private IEnumerator ExecuteGroupHealSequence(List<HealIntent> intents)
    {
        foreach (HealIntent intent in intents)
        {
            Unit unit = UnitRegistry.GetAvatarByBattleID(intent.TargetID);
            unit.Presentation.HandleHealIntent(intent);
        }

        yield return new WaitForSeconds(0.5f);
    }

    [Header("全局统一表现资源")]
    public GameObject levelUpVfxPrefab;

    public void RequestGroupLevelUpSequence(SequenceChoice choice, List<Unit> units)
    {
        if (units == null || units.Count == 0) return;
        EnqueueSequence(choice, ExecuteGroupLevelUpSequence(units));
    }

    private IEnumerator ExecuteGroupLevelUpSequence(List<Unit> units)
    {
        if (levelUpVfxPrefab == null)
        {
            Debug.LogWarning("<color=red>[CombatDirector] 缺失全局升级特效 Prefab，已跳过演出！</color>");
            yield break;
        }

        foreach (Unit unit in units)
        {
            GameObject vfx = Instantiate(levelUpVfxPrefab, unit.transform.position, Quaternion.identity, unit.transform);

            SyncVfxSorting(vfx, unit);
        }

        yield return null;
    }

    private void SyncVfxSorting(GameObject vfx, Unit targetUnit)
    {
        var unitRenderer = targetUnit.GetComponentInChildren<SpriteRenderer>();
        if (unitRenderer == null) return;

        var vfxRenderers = vfx.GetComponentsInChildren<Renderer>();
        foreach (var r in vfxRenderers)
        {
            r.sortingLayerID = unitRenderer.sortingLayerID;
            r.sortingOrder = unitRenderer.sortingOrder + 1;
        }
    }

    public void RequestScavengeCorpsesSequece(SequenceChoice choice, List<Unit> corpses)
    {
        if (corpses == null || corpses.Count == 0) return;
        EnqueueSequence(choice, ExecuteScavengeCorpsesSequence(corpses));
    }

    public IEnumerator ExecuteScavengeCorpsesSequence(List<Unit> corpses)
    {
        foreach (Unit corpse in corpses)
        {
            StartCoroutine(corpse.Presentation.FadeOutAndRemoveCorpse());
        }
        yield return null;
    }

    public void RequestLightningStriketSequence(SequenceChoice choice, Unit caster, Node2D targetNode, SpellDefinition spell)
    {
        EnqueueSequence(choice, ExecuteLightningStrikeSequence(caster, targetNode, spell));
    }

    private IEnumerator ExecuteLightningStrikeSequence(Unit caster, Node2D targetNode, SpellDefinition spell)
    {
        Vector3 dir = (targetNode.worldPosition - caster.transform.position).normalized;
        caster.Presentation.PlayAttackAnimation(dir);

        if (spell.vfxPrefab != null)
        {
            GameObject vfxObj = Instantiate(spell.vfxPrefab, targetNode.worldPosition, Quaternion.identity);

            LightningStrikeVFX lightning = vfxObj.GetComponent<LightningStrikeVFX>();
            if (lightning != null) lightning.SpawnLightning(targetNode);
        }

        yield return new WaitForSeconds(spell.vfxImpactDelay);
    }

    public void RequestPrintLogSequence(SequenceChoice choice, int historyID)
    {
        EnqueueSequence(choice, ExecutePrintLogSequence(historyID));
    }

    private IEnumerator ExecutePrintLogSequence(int historyID)
    {
        CombatEvent.TriggerCombatLogPrintRequested(historyID);

        yield break;
    }
}