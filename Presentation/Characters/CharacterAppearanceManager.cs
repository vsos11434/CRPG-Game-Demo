using UnityEngine;
using UnityEngine.U2D.Animation;

[RequireComponent(typeof(EquipmentSystem))]
public class CharacterAppearanceManager : MonoBehaviour
{
    [Header("1. 核心系统依赖")]
    public Animator animator;

    public WeaponDepthController depthController;
    private EquipmentSystem equipmentSystem;

    [Header("2. 主手绑定 (06tla)")]
    public SpriteResolver mainHandResolver;

    public SpriteRenderer mainHandRenderer;

    [Header("3. 副手绑定 (07tlb)")]
    public SpriteResolver offHandResolver;

    public SpriteRenderer offHandRenderer;

    [Header("4. 默认状态")]
    [Tooltip("当双手空空时，使用的默认动画模组 (包含空手动作和默认层级)")]
    public WeaponAnimProfile defaultUnarmedProfile;

    private void Awake()
    {
        equipmentSystem = GetComponent<EquipmentSystem>();
    }

    private void OnEnable()
    {
        if (equipmentSystem != null)
            equipmentSystem.OnEquipmentChanged += RefreshAppearance;
    }

    private void OnDisable()
    {
        if (equipmentSystem != null)
            equipmentSystem.OnEquipmentChanged -= RefreshAppearance;
    }

    private void Start()
    {
        RefreshAppearance();
    }

    public void RefreshAppearance()
    {
        ItemInstance mainItem = equipmentSystem.GetItemAt(EquipmentSystem.SLOT_MAIN_HAND);
        ItemInstance offItem = equipmentSystem.GetItemAt(EquipmentSystem.SLOT_OFF_HAND);

        EquipLogic mainLogic = mainItem?.EquipmentLogic;
        EquipLogic offLogic = offItem?.EquipmentLogic;

        UpdateSlotVisual(mainHandResolver, mainHandRenderer, mainLogic);
        UpdateSlotVisual(offHandResolver, offHandRenderer, offLogic);

        WeaponAnimProfile winningProfile = DetermineAnimProfile(mainLogic, offLogic);

        if (winningProfile != null)
        {
            if (animator != null && winningProfile.aoc != null)
            {
                animator.runtimeAnimatorController = winningProfile.aoc;
            }
            if (depthController != null)
            {
                depthController.SetProfile(winningProfile);
            }
        }
    }

    private void UpdateSlotVisual(SpriteResolver resolver, SpriteRenderer renderer, EquipLogic logic)
    {
        if (resolver == null || renderer == null) return;

        if (logic != null && !string.IsNullOrEmpty(logic.spriteCategory))
        {
            renderer.enabled = true;
            resolver.SetCategoryAndLabel(logic.spriteCategory, resolver.GetLabel() ?? "Frame_0");
        }
        else
        {
            renderer.enabled = false;
            resolver.SetCategoryAndLabel("", "");
        }
    }

    private WeaponAnimProfile DetermineAnimProfile(EquipLogic mainLogic, EquipLogic offLogic)
    {
        if (mainLogic != null && mainLogic.animProfile != null)
        {
            return mainLogic.animProfile;
        }

        if (offLogic != null && offLogic.animProfile != null)
        {
            return offLogic.animProfile;
        }

        return defaultUnarmedProfile;
    }

    public void SetSlotVisibilityTemp(int slotIndex, bool isVisible)
    {
        SpriteRenderer targetRenderer = null;
        SpriteResolver targetResolver = null;
        EquipLogic targetLogic = null;

        if (slotIndex == EquipmentSlotIndex.MAIN_HAND)
        {
            targetRenderer = mainHandRenderer;
            targetResolver = mainHandResolver;
            ItemInstance mainItem = equipmentSystem.GetItemAt(EquipmentSystem.SLOT_MAIN_HAND);
            targetLogic = mainItem?.EquipmentLogic;
        }
        else if (slotIndex == EquipmentSlotIndex.OFF_HAND)
        {
            targetRenderer = offHandRenderer;
            targetResolver = offHandResolver;
            ItemInstance offItem = equipmentSystem.GetItemAt(EquipmentSystem.SLOT_OFF_HAND);
            targetLogic = offItem?.EquipmentLogic;
        }

        if (targetRenderer != null && targetResolver != null)
        {
            if (isVisible)
            {
                UpdateSlotVisual(targetResolver, targetRenderer, targetLogic);
            }
            else
            {
                targetRenderer.enabled = false;
                targetResolver.SetCategoryAndLabel("", "");
            }
        }
    }
}