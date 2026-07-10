using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PartyPortraitUI : MonoBehaviour, IPointerClickHandler
{
    [Header("=== UI 组件引用 ===")]
    [SerializeField] private RectTransform rectTransform;

    [SerializeField] private Image portraitImage;
    [SerializeField] private Image leaderBorder;
    [SerializeField] private RectTransform hpOverlay;

    [Header("=== 动画参数 ===")]
    [SerializeField] private float moveLerpSpeed = 15f;

    public int GlobalID { get; private set; } = -1;
    private Vector2 targetPosition;

    private void Awake()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
    }

    private void Update()
    {
        if (Vector2.Distance(rectTransform.anchoredPosition, targetPosition) > 0.1f)
        {
            rectTransform.anchoredPosition = Vector2.Lerp(rectTransform.anchoredPosition, targetPosition, Time.deltaTime * moveLerpSpeed);
        }
        else if (rectTransform.anchoredPosition != targetPosition)
        {
            rectTransform.anchoredPosition = targetPosition;
        }
    }

    public void SyncVisuals(PartyPortraitUIData data)
    {
        GlobalID = data.globalID;

        if (portraitImage != null) portraitImage.sprite = data.portraitSprite;
        if (leaderBorder != null) leaderBorder.gameObject.SetActive(data.isLeader);

        if (hpOverlay != null)
        {
            float lostHpRatio = Mathf.Clamp01(1f - data.hpRatio);
            hpOverlay.localScale = new Vector3(1f, lostHpRatio, 1f);
        }

        if (portraitImage != null) portraitImage.color = data.isDead ? Color.gray : Color.white;
    }

    public void SetTargetPosition(Vector2 newTargetPos, bool snapInstantly = false)
    {
        targetPosition = newTargetPos;
        if (snapInstantly)
        {
            rectTransform.anchoredPosition = targetPosition;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (GlobalID != -1)
        {
            EventManager.TriggerPortraitClicked(GlobalID);
        }
    }
}