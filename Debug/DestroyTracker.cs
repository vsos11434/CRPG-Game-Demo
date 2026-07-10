using UnityEngine;

public class DestroyTracker : MonoBehaviour
{
    private void OnDestroy()
    {
        if (Application.isPlaying)
        {
            string stackTrace = System.Environment.StackTrace;

            Debug.LogWarning($"<color=red><b>[抓到凶手了]</b></color> 物体 '{gameObject.name}' 被销毁了！\n查看下方的调用栈来定位是哪个脚本干的：\n{stackTrace}", gameObject);
        }
    }
}