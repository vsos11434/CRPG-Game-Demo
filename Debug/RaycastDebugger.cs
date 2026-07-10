using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class RaycastDebugger2D : MonoBehaviour
{
    [Header("设置")]
    [Tooltip("是否也打印出鼠标位置下的所有重叠对象")]
    public bool logAllHits = false;

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            bool hitUI = CheckUI();
            bool hitPhysics2D = CheckPhysics2D();

            if (!hitUI && !hitPhysics2D)
            {
                Debug.Log("<color=yellow>[空点击]</color> 鼠标位置没有任何 UI 或 2D 碰撞体。");
            }
        }
    }

    private bool CheckUI()
    {
        if (EventSystem.current == null) return false;

        PointerEventData pointerData = new PointerEventData(EventSystem.current)
        {
            position = Input.mousePosition
        };

        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointerData, results);

        if (results.Count > 0)
        {
            GameObject topUI = results[0].gameObject;
            string logMsg = $"<color=red>[UI 拦截]</color> 罪魁祸首: <b>{topUI.name}</b> | Layer: {LayerMask.LayerToName(topUI.layer)}";

            if (logAllHits && results.Count > 1)
            {
                logMsg += " | 遮挡的底层UI: ";
                for (int i = 1; i < results.Count; i++)
                {
                    logMsg += results[i].gameObject.name + (i == results.Count - 1 ? "" : ", ");
                }
            }

            Debug.Log(logMsg);
            return true;
        }

        return false;
    }

    private bool CheckPhysics2D()
    {
        if (Camera.main == null) return false;

        Vector2 mouseWorldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);

        if (logAllHits)
        {
            Collider2D[] hits = Physics2D.OverlapPointAll(mouseWorldPos);
            if (hits.Length > 0)
            {
                string logMsg = $"<color=green>[2D 物理拦截]</color> 罪魁祸首: <b>{hits[0].gameObject.name}</b> | Layer: {LayerMask.LayerToName(hits[0].gameObject.layer)}";

                if (hits.Length > 1)
                {
                    logMsg += " | 遮挡的底层物体: ";
                    for (int i = 1; i < hits.Length; i++)
                    {
                        logMsg += hits[i].gameObject.name + (i == hits.Length - 1 ? "" : ", ");
                    }
                }

                Debug.Log(logMsg);
                return true;
            }
        }
        else
        {
            Collider2D hit = Physics2D.OverlapPoint(mouseWorldPos);
            if (hit != null)
            {
                Debug.Log($"<color=green>[2D 物理拦截]</color> 罪魁祸首: <b>{hit.gameObject.name}</b> | Layer: {LayerMask.LayerToName(hit.gameObject.layer)}");
                return true;
            }
        }

        return false;
    }
}