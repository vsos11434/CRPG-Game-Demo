using System.Collections.Generic;
using UnityEngine;

public enum HandSlot
{
    MainHand,
    OffHand
}

[System.Serializable]
public struct FrameLayerOverride
{
    [Tooltip("需要重写的绝对帧名，如 'Frame_522'")]
    public string frameName;

    [Tooltip("目标手部位")]
    public HandSlot targetHand;

    [Tooltip("强行改变的 Order in Layer")]
    public int overrideOrder;
}

[System.Serializable]
public struct DirectionalDepthRule
{
    [Tooltip("主手 (例如 06tla) 的 Sorting Order")]
    public int mainHandOrder;

    [Tooltip("副手 (例如 07tlb) 的 Sorting Order")]
    public int offHandOrder;
}

[CreateAssetMenu(menuName = "Game/Equipment/Weapon Anim Profile")]
public class WeaponAnimProfile : ScriptableObject
{
    [Header("1. 动画模组")]
    [Tooltip("这套动作对应的 AOC (例如: AOC_SwordShield)")]
    public AnimatorOverrideController aoc;

    [Header("2. 四方向层级规则")]
    [Tooltip("面朝上 (Y>0, 背对镜头)")]
    public DirectionalDepthRule faceUp = new DirectionalDepthRule { mainHandOrder = -2, offHandOrder = -3 };

    [Tooltip("面朝下 (Y<0, 正对镜头)")]
    public DirectionalDepthRule faceDown = new DirectionalDepthRule { mainHandOrder = 6, offHandOrder = 7 };

    [Tooltip("面朝左 (X<0)")]
    public DirectionalDepthRule faceLeft = new DirectionalDepthRule { mainHandOrder = 6, offHandOrder = -3 };

    [Tooltip("面朝右 (X>0)")]
    public DirectionalDepthRule faceRight = new DirectionalDepthRule { mainHandOrder = 6, offHandOrder = -3 };

    [Header("3. 例外图层重写 (处理特定动作遮挡)")]
    [Tooltip("在这里添加那些极少数不符合四方向规律的特殊帧")]
    public List<FrameLayerOverride> exceptionFrames = new List<FrameLayerOverride>();
}