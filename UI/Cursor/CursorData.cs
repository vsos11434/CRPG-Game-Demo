using UnityEngine;

[CreateAssetMenu(fileName = "NewCursorData", menuName = "Game/Cursor/Cursor Data")]
public class CursorData : ScriptableObject
{
    [Header("外观设置")]
    [Tooltip("如果是动画鼠标，请按顺序放入多张图片；如果是静态，只放一张")]
    public Texture2D[] frames;

    [Tooltip("点击判定点（左上角为 0,0）。例如准星通常设为图片中心")]
    public Vector2 hotSpot = Vector2.zero;

    [Header("动画设置")]
    [Tooltip("每秒播放多少帧。静态鼠标此项无效")]
    public float frameRate = 10f;

    public bool IsAnimated => frames != null && frames.Length > 1;
}