using SaveSystem;
using System.Collections.Generic;
using UIGuild;
using UnityEngine;
using UnityEngine.UI;

[UIRoute(UIContext.Global, false)]
public class SaveLoadUIView : MonoBehaviour, IUIContract
{
    [field: SerializeField] public UILayer UILayer { get; set; } = UILayer.SystemMenu;
    public bool IsEscapable => true;
    public Transform Transform => transform;
    public GameObject GameObject => gameObject;

    [Header("UI 引用")]
    public RectTransform contentParent; public SaveSlotUIPanel slotPrefab;

    public System.Action<int> OnSlotSelected;

    private List<SaveSlotUIPanel> _activeSlots = new List<SaveSlotUIPanel>();

    public void Open()
    {
        gameObject.SetActive(true);
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    public void Refresh()
    { }

    public void PopulateSlots(List<SaveHeader> headers)
    {
        foreach (var slot in _activeSlots) Destroy(slot.gameObject);
        _activeSlots.Clear();

        foreach (var header in headers)
        {
            SaveSlotUIPanel newSlot = Instantiate(slotPrefab, contentParent);
            newSlot.Setup(header);

            newSlot.OnSlotClicked += HandleSlotClicked;

            _activeSlots.Add(newSlot);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(contentParent);
    }

    private void HandleSlotClicked(int slotIndex)
    {
        Debug.Log($"玩家在 UI 上点击了槽位: {slotIndex}");
        OnSlotSelected?.Invoke(slotIndex);
    }
}