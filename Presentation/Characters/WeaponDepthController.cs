using System.Collections.Generic;
using UnityEngine;

public class WeaponDepthController : MonoBehaviour
{
    [Header("1. Animator 与 参数配置")]
    public Animator targetAnimator;

    public string paramFaceX = "InputX";
    public string paramFaceY = "InputY";

    [Header("2. 武器渲染器绑定")]
    public SpriteRenderer mainHandRenderer;

    public SpriteRenderer offHandRenderer;

    [Tooltip("用于读取当前播放到了哪一帧")]
    public SpriteRenderer masterRenderer;

    [Header("3. 当前生效的层级规则")]
    public WeaponAnimProfile currentProfile;

    private int hashFaceX;
    private int hashFaceY;

    private Dictionary<string, List<FrameLayerOverride>> exceptionDict = new Dictionary<string, List<FrameLayerOverride>>();

    private DirectionalDepthRule lastKnownRule;
    private bool hasInitializedRule = false;

    private void Start()
    {
        hashFaceX = Animator.StringToHash(paramFaceX);
        hashFaceY = Animator.StringToHash(paramFaceY);
    }

    private void LateUpdate()
    {
        if (targetAnimator == null || currentProfile == null || masterRenderer == null || masterRenderer.sprite == null) return;

        float x = targetAnimator.GetFloat(hashFaceX);
        float y = targetAnimator.GetFloat(hashFaceY);

        if (Mathf.Abs(x) >= 0.01f || Mathf.Abs(y) >= 0.01f)
        {
            if (Mathf.Abs(x) > Mathf.Abs(y))
            {
                lastKnownRule = x > 0 ? currentProfile.faceRight : currentProfile.faceLeft;
            }
            else
            {
                lastKnownRule = y > 0 ? currentProfile.faceUp : currentProfile.faceDown;
            }
            hasInitializedRule = true;
        }
        else if (!hasInitializedRule)
        {
            lastKnownRule = currentProfile.faceDown;
            hasInitializedRule = true;
        }

        int finalMainOrder = lastKnownRule.mainHandOrder;
        int finalOffOrder = lastKnownRule.offHandOrder;

        string currentFrameName = masterRenderer.sprite.name;
        if (exceptionDict.TryGetValue(currentFrameName, out List<FrameLayerOverride> overrides))
        {
            foreach (var ex in overrides)
            {
                if (ex.targetHand == HandSlot.MainHand) finalMainOrder = ex.overrideOrder;
                else if (ex.targetHand == HandSlot.OffHand) finalOffOrder = ex.overrideOrder;
            }
        }

        ApplySortingOrders(finalMainOrder, finalOffOrder);
    }

    private void ApplySortingOrders(int mainOrder, int offOrder)
    {
        if (mainHandRenderer != null && mainHandRenderer.sortingOrder != mainOrder)
            mainHandRenderer.sortingOrder = mainOrder;

        if (offHandRenderer != null && offHandRenderer.sortingOrder != offOrder)
            offHandRenderer.sortingOrder = offOrder;
    }

    public void SetProfile(WeaponAnimProfile newProfile)
    {
        currentProfile = newProfile;
        BuildExceptionDictionary();

        if (currentProfile != null)
        {
            lastKnownRule = currentProfile.faceDown;
            hasInitializedRule = false;
        }
    }

    private void BuildExceptionDictionary()
    {
        exceptionDict.Clear();
        if (currentProfile == null) return;

        foreach (var ex in currentProfile.exceptionFrames)
        {
            string cleanFrameName = ex.frameName.Trim();
            if (!exceptionDict.ContainsKey(cleanFrameName))
            {
                exceptionDict[cleanFrameName] = new List<FrameLayerOverride>();
            }
            exceptionDict[cleanFrameName].Add(ex);
        }
    }
}