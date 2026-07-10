using CombatLogSystem;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static class CombatLogTranslator
{
    private const string COLOR_ACTION = "#FFD700";
    private const string COLOR_NAME = "#00FFFF";
    private const string COLOR_DAMAGE = "#FF4500";
    private const string COLOR_HEAL = "#32CD32";

    private static readonly Dictionary<ActionID, string> ActionKeyMap = new Dictionary<ActionID, string>
    {
        { ActionID.MainHandAttack, TextKeys.ActionNameMainHandAttack },
        { ActionID.OffHandAttack, TextKeys.ActionNameOffHandAttack },
        { ActionID.Dash, TextKeys.ActionNameDash },
        { ActionID.Throw, TextKeys.ActionNameThrow },
        { ActionID.Push, TextKeys.ActionNamePush },
        { ActionID.SpellCast, TextKeys.ActionNameSpellCast },
        { ActionID.Help, TextKeys.ActionNameHelp },
        { ActionID.Defend, TextKeys.ActionNameDefend },
        { ActionID.Disengage, TextKeys.ActionNameDisengage },
        { ActionID.Dip, TextKeys.ActionNameDip },
            };

    public static string TranslateEntry(CombatLogEntryDTO baseEntry)
    {
        if (baseEntry == null) return string.Empty;

        return baseEntry.EntryType switch
        {
            LogEntryType.Action => TranslateActionLog(baseEntry as ActionLogDTO),
            LogEntryType.StateChange => TranslateStateChangeLog(baseEntry as StateChangeLogDTO),
            LogEntryType.TurnLifecycle => TranslateTurnPhaseLog(baseEntry as TurnPhaseLogDTO),
            LogEntryType.UnitLifecycle => TranslateUnitLifecycleLog(baseEntry as UnitLifecycleLogDTO),
            _ => $"[Entry {baseEntry.HistoryID}]"
        };
    }

    private static string TranslateActionLog(ActionLogDTO entry)
    {
        string actionName;

        if (entry.ActionID == ActionID.None)
        {
            Debug.LogError($"ActionLog with None ActionID at HistoryID {entry.HistoryID}");
            return string.Empty;
        }
        else
        {
            actionName = GetActionName(entry.ActionID);
        }

        string sourceName = GetUnitNameWithLink(entry.SourceUnitID);
        string targetName = GetUnitNameWithLink(entry.TargetUnitID);

        bool isSimple = entry.RollDetails.Count == 0 && entry.DamageDetails.Count == 0 && entry.HealDetails.Count == 0;

        if (isSimple)
        {
            if (entry.UUID > 0)
            {
                string verbUse = LocalizationManager.Instance.GetText(TextKeys.CombatLogVerbUse);
                string itemName = GetItemOrSpellName(entry);
                return LocalizationManager.Instance.GetFormatText(TextKeys.CombatLogActionItemExecution, actionName, sourceName, verbUse, itemName);
            }
            return LocalizationManager.Instance.GetFormatText(TextKeys.CombatLogActionSimpleExecution, actionName, sourceName);
        }

        if (entry.ChildHistoryIDs.Count > 0)
        {
            string verbUse = LocalizationManager.Instance.GetText(TextKeys.CombatLogVerbUse);
            string itemName = GetItemOrSpellName(entry);
            return LocalizationManager.Instance.GetFormatText(TextKeys.CombatLogMultiTargetHeader, actionName, sourceName, verbUse, itemName);
        }

        string outcomeText;
        bool isHeal = entry.HealDetails.Count > 0;

        if (isHeal)
        {
            var heal = entry.HealDetails[0];
            string healAmountStr = $"<link=\"Heal_{entry.HistoryID}\"><color={COLOR_HEAL}>{heal.TotalHeal}</color></link>";
            string statName = LocalizationManager.Instance.GetText(TextKeys.UnitStatHp);
            outcomeText = $"{healAmountStr} {statName}";
        }
        else
        {
            outcomeText = BuildOutcomeString(entry);
        }

        if (entry.ParentHistoryID != -1)
        {
            string resultText = GetResultText(entry);
            return LocalizationManager.Instance.GetFormatText(TextKeys.CombatLogMultiTargetEntry, "", resultText, targetName, outcomeText);
        }

        if (isHeal)
        {
            string verbRestore = LocalizationManager.Instance.GetText(TextKeys.CombatLogVerbRestore);

            if (entry.UUID > 0)
            {
                string verbUse = LocalizationManager.Instance.GetText(TextKeys.CombatLogVerbUse);
                string itemName = GetItemOrSpellName(entry);
                return LocalizationManager.Instance.GetFormatText(
                    TextKeys.CombatLogActionItemRestoreStat,
                    actionName, sourceName, verbUse, itemName, verbRestore, targetName, outcomeText);
            }
            else
            {
                return LocalizationManager.Instance.GetFormatText(
                    TextKeys.CombatLogUnitRestoreStat,
                    actionName, sourceName, verbRestore, targetName, outcomeText);
            }
        }
        else
        {
            string resultText = GetResultText(entry);
            if (entry.UUID > 0)
            {
                string itemNameOrSpell = GetItemOrSpellName(entry);
                string verbUse = LocalizationManager.Instance.GetText(TextKeys.CombatLogVerbUse);
                return LocalizationManager.Instance.GetFormatText(
                    TextKeys.CombatLogActionItemTargetResult,
                    actionName, sourceName, verbUse, itemNameOrSpell, resultText, targetName, outcomeText);
            }
            else
            {
                return LocalizationManager.Instance.GetFormatText(
                    TextKeys.CombatLogActionTargetResult,
                    actionName, sourceName, resultText, targetName, outcomeText);
            }
        }
    }

    private static string GetActionName(ActionID id)
    {
        string key = $"ActionName{id}";
        return $"<color={COLOR_ACTION}>{LocalizationManager.Instance.GetText(key)}</color>";
    }

    private static string GetItemOrSpellName(ActionLogDTO entry)
    {
        if (entry.IsSpell)
        {
            var spellDef = SpellRegistry.GetSpellDefinition(entry.UUID);
            return spellDef != null ? LocalizationManager.Instance.GetText(spellDef.spellNameKey) : "???";
        }
        else
        {
            var itemInst = RuntimeItemManager.GetItem(entry.UUID);
            return itemInst != null ? itemInst.GetFullName() : "???";
        }
    }

    private static string GetResultText(ActionLogDTO entry)
    {
        if (entry.RollDetails.Count == 0) return string.Empty;
        RollTooltipData roll = entry.RollDetails[0];
        DamageTooltipData dmg = entry.DamageDetails.Count > 0 ? entry.DamageDetails[0] : default;

        if (entry.ActionID == ActionID.Push)
        {
            return LocalizationManager.Instance.GetText(entry.IsSuccess ? TextKeys.CombatLogResultSuccess : TextKeys.CombatLogResultFail);
        }

        string key;
        if (roll.IsCritSuccess) key = TextKeys.CombatLogResultCriticalSuccess;
        else if (roll.IsCritFail) key = TextKeys.CombatLogResultCriticalFail;
        else if (dmg.IsGlance) key = TextKeys.CombatLogResultGraze;
        else if (dmg.IsEvaded) key = TextKeys.CombatLogResultMiss;
        else key = TextKeys.CombatLogResultHit;

        return LocalizationManager.Instance.GetText(key);
    }

    private static string BuildOutcomeString(ActionLogDTO entry)
    {
        StringBuilder sb = new StringBuilder();

        if (entry.DamageDetails.Count > 0)
        {
            var dmg = entry.DamageDetails[0];
            if (dmg.IsEvaded) return LocalizationManager.Instance.GetText(TextKeys.CombatLogResultMiss);
            sb.Append($"<link=\"Damage_{entry.HistoryID}\"><color={COLOR_DAMAGE}>");
            foreach (var kvp in dmg.DamageBreakdown)
            {
                sb.Append(kvp.Value);
                sb.Append(LocalizationManager.Instance.GetText($"DamageType{kvp.Key}"));
            }
            sb.Append("</color></link>");
        }
        else if (entry.HealDetails.Count > 0)
        {
            var heal = entry.HealDetails[0];
            string healWord = LocalizationManager.Instance.GetText(TextKeys.UnitStatHp);
            sb.Append($"<link=\"Heal_{entry.HistoryID}\"><color={COLOR_HEAL}>{heal.TotalHeal}{healWord}</color></link>");
        }

        return sb.ToString();
    }

    private static string GetUnitNameWithLink(int battleID)
    {
        if (TurnManager.Instance == null || !TurnManager.Instance.RealBattleState.IsAllocated)
        {
            Debug.LogError("TurnManager or RealBattleState is not ready. Cannot get unit name.");
        }

        if (!TurnManager.Instance.RealBattleState.IsValidBattleID(battleID))
        {
            string envName = LocalizationManager.Instance.GetText(TextKeys.UnitNameEnvironment);
            if (envName.StartsWith("[")) envName = "环境"; return $"<color={COLOR_NAME}>{envName}</color>";
        }

        Unit unit = UnitRegistry.GetAvatarByBattleID(battleID);
        if (unit == null) return "???";

        string localizedName = LocalizationManager.Instance.GetText(unit.unitName);
        return $"<link=\"Cam_{battleID}\"><color={COLOR_NAME}>{localizedName}</color></link>";
    }

    private static string TranslateStateChangeLog(StateChangeLogDTO entry)
    {
        string targetName = GetUnitNameWithLink(entry.TargetUnitID);
        string verb = entry.IsAdded ? LocalizationManager.Instance.GetText(TextKeys.CombatLogVerbGain) : LocalizationManager.Instance.GetText(TextKeys.CombatLogVerbLose);

        string factName = "???";
        var factDef = UnitFactRegistry.GetUnitFactDefinition(entry.UnitFactID);
        if (factDef != null && !string.IsNullOrEmpty(factDef.unitFactNameKey))
        {
            factName = LocalizationManager.Instance.GetText(factDef.unitFactNameKey);
        }

        string stateWord = $"<color={COLOR_ACTION}>{LocalizationManager.Instance.GetText(TextKeys.UnitFactUnitFact)}</color>";
        return LocalizationManager.Instance.GetFormatText(
    TextKeys.CombatLogUnitFactGained,
    stateWord, targetName, verb, factName);
    }

    private static string TranslateTurnPhaseLog(TurnPhaseLogDTO entry)
    {
        if (entry.PhaseType == TurnLifecyclePhase.StartRound)
        {
            return LocalizationManager.Instance.GetFormatText(TextKeys.CombatLogHeaderRound, entry.RoundIndex);
        }
        else if (entry.PhaseType == TurnLifecyclePhase.ActiveBlock)
        {
            string unitName = GetUnitNameWithLink(entry.PrimaryUnitID);
            string poolText = LocalizationManager.Instance.GetFormatText(TextKeys.CombatLogTurnLifeCycleActionPool, unitName);
            string headerPhase = $"<color={COLOR_ACTION}>{LocalizationManager.Instance.GetText(TextKeys.CombatLogTurnLifeCycleRegularTurn)}</color>";

            return LocalizationManager.Instance.GetFormatText(TextKeys.CombatLogTurnActionPoolHeader, headerPhase, poolText);
        }
        return string.Empty;
    }

    private static string TranslateUnitLifecycleLog(UnitLifecycleLogDTO entry)
    {
        string targetName = GetUnitNameWithLink(entry.UnitID);
        string verb = LocalizationManager.Instance.GetText(entry.LifecycleVerbKey);
        string actionLabel = $"<color={COLOR_ACTION}>{verb}</color>";

        return LocalizationManager.Instance.GetFormatText(
TextKeys.CombatLogUnitLifecycle,
actionLabel,
targetName,
"",
verb);
    }
}