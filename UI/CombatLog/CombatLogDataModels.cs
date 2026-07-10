using System;
using System.Collections.Generic;

namespace CombatLogSystem
{
    public enum LogEntryType
    {
        None = 0,
        TurnLifecycle = 1, Action = 2, StateChange = 3, UnitLifecycle = 4
    }

    public enum TurnLifecyclePhase
    {
        StartRound,
        ActiveBlock,
        Wait,
        EndTurn
    }

    public abstract class BaseTooltipData
    {
        public string HeaderName;
    }

    public abstract class CombatLogEntryDTO
    {
        public int HistoryID { get; set; }
        public LogEntryType EntryType { get; protected set; }

        public List<int> ChildHistoryIDs { get; set; } = new List<int>();

        public int ParentHistoryID { get; set; } = -1;

        public CombatLogEntryDTO(
            LogEntryType entryType = LogEntryType.None, int historyID = -1,
            int parentHistoryID = -1,
            List<int> childHistoryIDs = default)
        {
            HistoryID = historyID;
            EntryType = entryType;
            ParentHistoryID = parentHistoryID;
            if (childHistoryIDs != null) ChildHistoryIDs = childHistoryIDs;
        }
    }

    public class TurnPhaseLogDTO : CombatLogEntryDTO
    {
        public int PrimaryUnitID;
        public int RoundIndex;
        public int[] BlockUnitIDs; public TurnLifecyclePhase PhaseType { get; set; }

        public TurnPhaseLogDTO() : base(LogEntryType.TurnLifecycle)
        {
        }

        public TurnPhaseLogDTO(int primaryUnitID, int roundIndex, TurnLifecyclePhase phaseType, int[] blockUnitIDs = default) : this()
        {
            PrimaryUnitID = primaryUnitID;
            RoundIndex = roundIndex;
            BlockUnitIDs = blockUnitIDs ?? Array.Empty<int>();
            PhaseType = phaseType;
        }
    }

    public class UnitLifecycleLogDTO : CombatLogEntryDTO
    {
        public int UnitID;
        public string LifecycleVerbKey;

        public UnitLifecycleLogDTO()
        { EntryType = LogEntryType.UnitLifecycle; }

        public UnitLifecycleLogDTO(int unitID, string verbKey) : this()
        {
            UnitID = unitID;
            LifecycleVerbKey = verbKey;
        }
    }

    public class ActionLogDTO : CombatLogEntryDTO
    {
        public int SourceUnitID;
        public int TargetUnitID;
        public ActionID ActionID;
        public int UUID;
        public bool IsSuccess;
        public bool IsSpell => ActionID == ActionID.SpellCast;

        public List<RollTooltipData> RollDetails = new List<RollTooltipData>();
        public List<DamageTooltipData> DamageDetails = new List<DamageTooltipData>();
        public List<HealTooltipData> HealDetails = new List<HealTooltipData>();

        public ActionLogDTO() : base(LogEntryType.Action)
        {
        }

        public ActionLogDTO(
    int sourceUnitID,
    ActionID actionID,
    int uUID = -1,
    int targetUnitID = -1,
    bool isSuccess = false,
    List<RollTooltipData> rollDetails = default,
    List<DamageTooltipData> damageDetails = default,
    List<HealTooltipData> healDetails = default) : this()
        {
            SourceUnitID = sourceUnitID;
            TargetUnitID = targetUnitID;
            ActionID = actionID;
            UUID = uUID;
            IsSuccess = isSuccess;

            RollDetails = rollDetails ?? new List<RollTooltipData>();
            DamageDetails = damageDetails ?? new List<DamageTooltipData>();
            HealDetails = healDetails ?? new List<HealTooltipData>();
        }
    }

    public class StateChangeLogDTO : CombatLogEntryDTO
    {
        public int TargetUnitID;
        public int UnitFactID; public bool IsAdded;

        public StateChangeLogDTO() : base(LogEntryType.StateChange)
        {
        }

        public StateChangeLogDTO(int targetUnitID, int unitFactID, bool isAdded) : this()
        {
            TargetUnitID = targetUnitID;
            UnitFactID = unitFactID;
            IsAdded = isAdded;
        }
    }

    public class RollTooltipData : BaseTooltipData
    {
        public RollType RollType;
        public float NaturalRoll;
        public float FinalScore;
        public int TargetDC;
        public bool IsCritSuccess;
        public bool IsCritFail;

        public List<ModifierRecord> Modifiers = new List<ModifierRecord>();

        public RollTooltipData()
        { HeaderName = "检定明细"; }

        public RollTooltipData(
            RollType rollType, float naturalRoll, float finalScore, int targetDC,
            bool isCritSuccess = false, bool isCritFail = false, List<ModifierRecord> modifiers = default) : this()
        {
            RollType = rollType;
            NaturalRoll = naturalRoll;
            FinalScore = finalScore;
            TargetDC = targetDC;
            IsCritSuccess = isCritSuccess;
            IsCritFail = isCritFail;
            Modifiers = modifiers ?? new List<ModifierRecord>();
        }

        public RollTooltipData(RollIntent intent)
        {
            RollType = intent.Type;
            NaturalRoll = intent.NaturalRollFloat;
            FinalScore = intent.PrecisionScoreCache;
            TargetDC = intent.TargetDC;
            IsCritSuccess = intent.IsCriticalSuccess;
            IsCritFail = intent.IsCriticalFailure;
        }
    }

    public class DamageTooltipData : BaseTooltipData
    {
        public int TotalDamage;
        public bool IsEvaded;
        public bool IsGlance;

        public Dictionary<DamageType, int> DamageBreakdown = new Dictionary<DamageType, int>();

        public List<ModifierRecord> Modifiers = new List<ModifierRecord>();

        public DamageTooltipData()
        { HeaderName = "伤害明细"; }

        public DamageTooltipData(int totalDamage, bool isEvaded, bool isGlance, Dictionary<DamageType, int> damageBreakdown = default, List<ModifierRecord> modifiers = default) : this()
        {
            TotalDamage = totalDamage;
            IsEvaded = isEvaded;
            IsGlance = isGlance;
            DamageBreakdown = damageBreakdown ?? new Dictionary<DamageType, int>();
            Modifiers = modifiers ?? new List<ModifierRecord>();
        }

        public DamageTooltipData(DamageIntent intent)
        {
            TotalDamage = intent.FinalDamageBundle.GetTotalDamage();
            IsEvaded = intent.IsEvaded;
            IsGlance = intent.IsGlance;
        }
    }

    public class HealTooltipData : BaseTooltipData
    {
        public int TotalHeal;
        public bool IsVetoed;
        public bool IsRevive;
        public List<ModifierRecord> Modifiers = new List<ModifierRecord>();

        public HealTooltipData()
        { HeaderName = "治疗明细"; }

        public HealTooltipData(int totalHeal, bool isVetoed, bool isRevive, List<ModifierRecord> modifiers = default) : this()
        {
            TotalHeal = totalHeal;
            IsVetoed = isVetoed;
            IsRevive = isRevive;
            Modifiers = modifiers ?? new List<ModifierRecord>();
        }
    }

    public struct ModifierRecord
    {
        public string SourceModifierKey; public OperationType OpType;
        public float Value;

        public ModifierRecord(string sourceKey, OperationType opType, float value)
        {
            SourceModifierKey = sourceKey;
            OpType = opType;
            Value = value;
        }
    }
}