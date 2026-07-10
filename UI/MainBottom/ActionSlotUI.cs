using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ActionSlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Header("UI References")]
    public Image slotBackgroundImage; public Image iconImage; public ShinyRotationController glowBorder;

    [Header("Colors Config")]
    public Color normalSlotColor = Color.black; public Color disabledSlotColor = new Color(1f, 0f, 0f, 0.5f);

    public Color normalIconColor = new Color32(88, 55, 35, 255); public Color noResourceIconColor = new Color32(128, 128, 128, 255);

    [Header("Slot Identity")]
    public int slotId; public ActionResourceType rowType;

    private BaseAction boundAction;
    private bool isConditionDisabled; private bool isResourceDisabled; private bool isPendingConfirm;
    private MainBottomUIPanel parentPanel;
    private bool isInEditMode;

    private void Awake()
    {
        parentPanel = GetComponentInParent<MainBottomUIPanel>();

        if (glowBorder != null) glowBorder.SetEffectActive(false);
    }

    public void BindAction(BaseAction action)
    {
        boundAction = action;

        if (boundAction != null)
        {
            string stateKey = boundAction.GetVisualStateKey();
            Sprite targetIcon = ActionPresentationRegistry.Instance.GetIcon(boundAction.actionID, stateKey);

            if (targetIcon != null)
            {
                iconImage.sprite = targetIcon;
                iconImage.gameObject.SetActive(true); gameObject.SetActive(true); return;
            }
        }
    }

    public void ClearSlot()
    {
        boundAction = null;
        iconImage.sprite = null;
        iconImage.gameObject.SetActive(false); gameObject.SetActive(true);
        slotBackgroundImage.color = normalSlotColor;
        SetPendingConfirm(false);
    }

    public void UpdateUsabilityState(bool conditionDisabled, bool resourceDisabled)
    {
        if (boundAction != null)
        {
            iconImage.sprite = ActionPresentationRegistry.Instance.GetIcon(boundAction.actionID, boundAction.GetVisualStateKey());
        }

        isConditionDisabled = conditionDisabled;
        isResourceDisabled = resourceDisabled;

        slotBackgroundImage.color = isConditionDisabled ? disabledSlotColor : normalSlotColor;

        iconImage.color = isResourceDisabled ? noResourceIconColor : normalIconColor;

        if (isConditionDisabled || isResourceDisabled)
        {
            SetPendingConfirm(false);
        }
    }

    public void SetPendingConfirm(bool pending)
    {
        isPendingConfirm = pending;
        if (isPendingConfirm)
        {
            glowBorder.ActivateWithMode(ShinyRotationController.RotationMode.ConstantAngular);
        }
        else
        {
            glowBorder.SetEffectActive(false);
        }
    }

    public BaseAction GetBoundAction()
    { return boundAction; }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (isInEditMode) return;

        if (boundAction == null) return;

        if (!isPendingConfirm && !isConditionDisabled && !isResourceDisabled)
        {
            glowBorder.ActivateWithMode(ShinyRotationController.RotationMode.ConstantLinear);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (isInEditMode) return;
        if (!isPendingConfirm)
        {
            glowBorder.SetEffectActive(false);
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;

        if (isInEditMode && parentPanel != null)
        {
            parentPanel.HandleSlotClickedInEditMode(this);
            return;
        }

        if (boundAction == null) return;

        if (isConditionDisabled || isResourceDisabled)
        {
            return;
        }

        EventManager.TriggerUIActionClicked(boundAction);
    }

    public void SetEditModeVisual(bool isEditing, bool isGreyedOut, ShinyRotationController.RotationMode? glowMode)
    {
        this.isInEditMode = isEditing;
        slotBackgroundImage.color = isGreyedOut ? disabledSlotColor : normalSlotColor;
        if (iconImage.sprite != null) iconImage.color = isGreyedOut ? noResourceIconColor : normalIconColor;

        if (glowMode.HasValue)
        {
            glowBorder.ActivateWithMode(glowMode.Value);
        }
        else
        {
            glowBorder.SetEffectActive(false);
        }
    }
}