using TMPro;
using UnityEngine;

public class UnitStatsPanel : MonoBehaviour
{
    [Header("生命与防御 (HP & AC)")]
    [SerializeField] private TextMeshProUGUI unitStatHpText; [SerializeField] private TextMeshProUGUI unitStatMaxHPText; [SerializeField] private TextMeshProUGUI unitStatArmorClassText;

    [Header("行动资源 (Action Points)")]
    [SerializeField] private TextMeshProUGUI unitStatActionPointsText; [SerializeField] private TextMeshProUGUI unitStatMaxActionPointsText; [SerializeField] private TextMeshProUGUI unitStatBonusActionPointsText; [SerializeField] private TextMeshProUGUI unitStatMaxBonusActionPointsText; [SerializeField] private TextMeshProUGUI unitStatRetaliationsPerRoundText;

    [Header("移动与空间距离 (Movement & Range)")]
    [SerializeField] private TextMeshProUGUI unitStatMovePointsText; [SerializeField] private TextMeshProUGUI unitStatMaxMovePointsText; [SerializeField] private TextMeshProUGUI unitStatMaxJumpRangeText; [SerializeField] private TextMeshProUGUI unitStatMaxThrowRangeText;

    [Header("六围属性 (Core Stats)")]
    [SerializeField] private TextMeshProUGUI unitStatStrengthText; [SerializeField] private TextMeshProUGUI unitStatDexterityText; [SerializeField] private TextMeshProUGUI unitStatConstitutionText; [SerializeField] private TextMeshProUGUI unitStatSpiritText; [SerializeField] private TextMeshProUGUI unitStatCharismaText;

    private Unit _currentUnit;

    private void OnEnable()
    {
        CombatEvent.OnUnitStateChanged += HandleUnitStateChanged;
        EventManager.OnUnitEquipmentChanged += HandleEquipmentChanged;
    }

    private void OnDisable()
    {
        CombatEvent.OnUnitStateChanged -= HandleUnitStateChanged;
        EventManager.OnUnitEquipmentChanged -= HandleEquipmentChanged;
    }

    public void Show(Unit unit)
    {
        _currentUnit = unit;
        gameObject.SetActive(true);
        Refresh();
    }

    public void Hide()
    {
        _currentUnit = null;
        gameObject.SetActive(false);
    }

    private void HandleUnitStateChanged(Unit changedUnit)
    {
        if (_currentUnit != null && changedUnit != null && changedUnit.globalID == _currentUnit.globalID)
        {
            Refresh();
        }
    }

    private void HandleEquipmentChanged(int battleID)
    {
        if (_currentUnit != null && _currentUnit.battleID == battleID)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        if (_currentUnit == null) return;

        ref BattleState battleState = ref TurnManager.Instance.RealBattleState;
        ref UnitState state = ref _currentUnit.GetStateRef();
        int id = _currentUnit.battleID;

        if (unitStatHpText != null) unitStatHpText.text = state.currentHP.ToString();
        if (unitStatActionPointsText != null) unitStatActionPointsText.text = state.actionPoints.ToString();
        if (unitStatBonusActionPointsText != null) unitStatBonusActionPointsText.text = state.bonusActionPoints.ToString();
        if (unitStatMovePointsText != null) unitStatMovePointsText.text = state.currentMovePoints.ToString();

        if (unitStatMaxHPText != null) unitStatMaxHPText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.MaxHP).ToString();
        if (unitStatArmorClassText != null) unitStatArmorClassText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.ArmorClass).ToString();

        if (unitStatMaxActionPointsText != null) unitStatMaxActionPointsText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.MaxActionPoints).ToString();
        if (unitStatMaxBonusActionPointsText != null) unitStatMaxBonusActionPointsText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.MaxBonusActionPoints).ToString();
        if (unitStatRetaliationsPerRoundText != null) unitStatRetaliationsPerRoundText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.RetaliationsPerRound).ToString();

        if (unitStatMaxMovePointsText != null) unitStatMaxMovePointsText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.MaxMovePoints).ToString();
        if (unitStatMaxJumpRangeText != null) unitStatMaxJumpRangeText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.MaxJumpRange).ToString();
        if (unitStatMaxThrowRangeText != null) unitStatMaxThrowRangeText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.MaxThrowRange).ToString();

        if (unitStatStrengthText != null) unitStatStrengthText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.Strength).ToString();
        if (unitStatDexterityText != null) unitStatDexterityText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.Dexterity).ToString();
        if (unitStatConstitutionText != null) unitStatConstitutionText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.Constitution).ToString();
        if (unitStatSpiritText != null) unitStatSpiritText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.Spirit).ToString();
        if (unitStatCharismaText != null) unitStatCharismaText.text = StatQueryPipeline.GetStat(ref battleState, id, StatQueryPhase.Charisma).ToString();
    }
}