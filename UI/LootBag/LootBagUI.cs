using Sirenix.OdinInspector;
using UIGuild;
using UnityEngine;

[UIRoute(UIContext.Exploration, autoOpen: false)]
public class LootBagUI : MonoBehaviour, IUIContract
{
    [field: SerializeField, LabelText("UI 层级")]
    public UILayer UILayer { get; set; } = UILayer.WindowInteraction;

    [field: SerializeField, LabelText("UI GameObject")]
    public GameObject GameObject { get; set; }

    [field: SerializeField, LabelText("UI Transform")]
    public Transform Transform { get; set; }

    [field: SerializeField, LabelText("UI IsEscapable")]
    public bool IsEscapable { get; set; } = true;

    [Header("复用写好的核心面板")]
    [SerializeField] private GameObject panelRoot;

    public InventoryPanelUI containerPanel;
    private LootBagState currentBag;

    private void OnEnable()
    {
        EventManager.OnUnitInventoryChanged += CheckIfEmpty;
        EventManager.OnUnitEquipmentChanged += CheckIfEmpty;
    }

    private void OnDisable()
    {
        EventManager.OnUnitInventoryChanged -= CheckIfEmpty;
        EventManager.OnUnitEquipmentChanged -= CheckIfEmpty;
    }

    public void Open()
    {
        panelRoot.SetActive(true);
    }

    public void Close()
    {
        if (currentBag != null)
        {
            containerPanel.Hide();
            currentBag = null;
        }
        panelRoot.SetActive(false);
    }

    public void Refresh()
    {
    }

    public bool TryInterceptCancel()
    {
        if (UIUtility.IsPointerOverComponent<ItemWidgetUI>())
        {
            return true;
        }

        return false;
    }

    public void CheckIfEmpty(int battleID) => CheckIfEmpty();

    public void CheckIfEmpty(InventoryData srcData, int srcIndex, InventoryData dstData, int dstIndex) => CheckIfEmpty();

    private void OpenBag(LootBagState bagState)
    {
        currentBag = bagState;
        panelRoot.SetActive(true);

        containerPanel.Show(bagState.ContainerData);
    }

    private void CloseBag()
    {
        if (currentBag == null) return;
        containerPanel.Hide();
        panelRoot.SetActive(false);
    }

    public void SetupData(LootBagState bagState)
    {
        currentBag = bagState;

        Debug.Log($"<color=magenta>[LootBagUI]</color> 正在 SetupData！准备把数据喂给 containerPanel... containerPanel 是否为空: {containerPanel == null}");

        if (containerPanel != null)
        {
            containerPanel.Show(bagState.ContainerData);
            Debug.Log($"<color=magenta>[LootBagUI]</color> 数据喂食完毕！InventoryPanelUI 应该开始生成格子了！");
        }
    }

    private void CheckIfEmpty()
    {
        if (currentBag == null) return;

        if (currentBag.IsEmpty())
        {
            ExplorationEvent.TriggerLootBagDestroyed(currentBag.BagID);

            UIManager.Instance.Hide<LootBagUI>();
        }
    }
}