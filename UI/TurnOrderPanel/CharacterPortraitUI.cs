using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CharacterPortraitUI : MonoBehaviour, IPointerClickHandler
{
    [Header("=== UI 组件引用 ===")]
    [SerializeField] private RectTransform rectTransform; [SerializeField] private RectTransform visualPivot;

    [SerializeField] private Image portraitImage; [SerializeField] private Image borderImage; [SerializeField] private GameObject turnInactiveOverlay; [SerializeField] private RectTransform hpOverlay; [SerializeField] private CanvasGroup canvasGroup;

    private float spawnDelayTimer = 0f;

    [Header("=== 策划调节参数 ===")]
    [SerializeField, Tooltip("移动平滑度")]
    private float moveLerpSpeed = 15f;

    [SerializeField, Tooltip("缩放平滑度")]
    private float scaleLerpSpeed = 12f;

    [SerializeField, Tooltip("淡入平滑度")] private float alphaLerpSpeed = 10f;
    [SerializeField, Tooltip("插入时从下方多远的位置升起")] private float spawnYOffset = -60f;

    [SerializeField, Tooltip("普通状态下的缩放比例")]
    private float normalScale = 1.0f;

    [SerializeField, Tooltip("处于同动池(ActiveBlock)时的放大比例")]
    private float activeScale = 1.2f;

    [SerializeField, Tooltip("处于焦点(Chosen)时的边框颜色")]
    private Color chosenBorderColor = Color.white;

    public int CurrentUIKey { get; private set; } = -1;
    public int BattleID { get; private set; } = -1; private bool isWaitStackSymbol = false;
    private Vector2 targetPosition;
    private float targetScale;
    private float targetAlpha;

    private void Awake()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        targetScale = normalScale;
        targetAlpha = 1f;
    }

    public void InitializeSpawnSequence(Vector2 finalTargetPos, float delay)
    {
        targetPosition = finalTargetPos;
        targetAlpha = 1f;

        rectTransform.anchoredPosition = new Vector2(finalTargetPos.x, spawnYOffset);
        canvasGroup.alpha = 0f;

        spawnDelayTimer = delay;
    }

    public void SyncVisuals(PortraitUIData data)
    {
        CurrentUIKey = data.uiKey;
        BattleID = data.battleID; isWaitStackSymbol = data.isWaitStackSymbol;
        if (data.isWaitStackSymbol)
        {
            if (turnInactiveOverlay != null) turnInactiveOverlay.SetActive(false);
            targetScale = normalScale;
            return;
        }

        if (portraitImage != null) portraitImage.sprite = data.portraitSprite;

        if (borderImage != null)
        {
            borderImage.color = data.isChosen ? chosenBorderColor : data.factionColor;
        }

        if (turnInactiveOverlay != null)
        {
            turnInactiveOverlay.SetActive(data.isTurnFinished && !data.isDead);
        }

        targetScale = data.isActiveBlock ? activeScale : normalScale;

        if (data.isActiveBlock)
        {
            rectTransform.SetAsLastSibling();
        }

        if (hpOverlay != null)
        {
            float lostHpRatio = Mathf.Clamp01(1f - data.hpRatio);
            hpOverlay.localScale = new Vector3(1f, lostHpRatio, 1f);
        }
    }

    public void SetTargetPosition(Vector2 newTargetPos)
    {
        if (Vector2.Distance(targetPosition, newTargetPos) > 0.01f)
        {
            targetPosition = newTargetPos;
        }
    }

    public void SnapToTargetPosition()
    {
        rectTransform.anchoredPosition = targetPosition;
        if (visualPivot != null) visualPivot.localScale = Vector3.one * targetScale;
        if (canvasGroup != null) canvasGroup.alpha = targetAlpha;
    }

    private void Update()
    {
        if (spawnDelayTimer > 0f)
        {
            spawnDelayTimer -= Time.deltaTime;
            return;
        }

        if (Vector2.Distance(rectTransform.anchoredPosition, targetPosition) > 0.1f)
            rectTransform.anchoredPosition = Vector2.Lerp(rectTransform.anchoredPosition, targetPosition, Time.deltaTime * moveLerpSpeed);

        if (visualPivot != null && Mathf.Abs(visualPivot.localScale.x - targetScale) > 0.01f)
        {
            float newScale = Mathf.Lerp(visualPivot.localScale.x, targetScale, Time.deltaTime * scaleLerpSpeed);
            visualPivot.localScale = new Vector3(newScale, newScale, 1f);
        }

        if (canvasGroup != null && Mathf.Abs(canvasGroup.alpha - targetAlpha) > 0.01f)
            canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, Time.deltaTime * alphaLerpSpeed);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (isWaitStackSymbol) return;

        if (BattleID != -1)
        {
            CombatEvent.TriggerTurnOrderPortraitClicked(BattleID);
        }
    }
}