using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public static class UIUtility
{
    private static List<RaycastResult> _raycastResults = new List<RaycastResult>();

    public static bool IsPointerOverComponent<T>() where T : Component
    {
        if (EventSystem.current == null || PlayerInputManager.Instance == null) return false;

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = PlayerInputManager.Instance.GetPointerPosition()
        };

        _raycastResults.Clear();
        EventSystem.current.RaycastAll(eventData, _raycastResults);

        foreach (RaycastResult result in _raycastResults)
        {
            if (result.gameObject.GetComponentInParent<T>() != null) return true;
        }
        return false;
    }
}