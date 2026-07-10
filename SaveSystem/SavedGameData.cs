using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;

namespace SaveSystem
{
    [Serializable]
    public struct TimeStamp
    {
        public long UtcTicks;

        public DateTime UtcDateTime => new DateTime(UtcTicks, DateTimeKind.Utc);

        public DateTime LocalDateTime => UtcDateTime.ToLocalTime();

        public int Year => LocalDateTime.Year;
        public int Month => LocalDateTime.Month;
        public int Day => LocalDateTime.Day;
        public int Hour => LocalDateTime.Hour;
        public int Minute => LocalDateTime.Minute;
        public int Second => LocalDateTime.Second;

        public TimeStamp(long ticks)
        {
            UtcTicks = ticks;
        }

        public TimeStamp(DateTime dateTime)
        {
            UtcTicks = dateTime.ToUniversalTime().Ticks;
        }

        public override string ToString()
        {
            DateTime local = LocalDateTime;
            return local.ToString("yyyy/MM/dd HH:mm:ss");
        }
    }

    [Serializable]
    public struct PlayTime
    {
        public double TotalSeconds;

        public PlayTime(double seconds) => TotalSeconds = seconds;

        public PlayTime(TimeSpan ts) => TotalSeconds = ts.TotalSeconds;

        public PlayTime(int hours, int minutes, int seconds)
        {
            TotalSeconds = new TimeSpan(hours, minutes, seconds).TotalSeconds;
        }

        public TimeSpan AsTimeSpan => TimeSpan.FromSeconds(TotalSeconds);

        public int Hours => (int)AsTimeSpan.TotalHours;
        public int Minutes => AsTimeSpan.Minutes;
        public int Seconds => AsTimeSpan.Seconds;

        public override string ToString()
        {
            return $"{(int)AsTimeSpan.TotalHours:D2}h {AsTimeSpan.Minutes:D2}m {AsTimeSpan.Seconds:D2}s";
        }
    }

    [Serializable]
    public struct GameVersion : IComparable<GameVersion>, IEquatable<GameVersion>
    {
        public byte major;
        public byte minor;
        public byte patch;

        public GameVersion(byte major, byte minor, byte patch)
        {
            this.major = major;
            this.minor = minor;
            this.patch = patch;
        }

        public bool Equals(GameVersion other)
        {
            return major == other.major && minor == other.minor && patch == other.patch;
        }

        public override bool Equals(object obj) => obj is GameVersion other && Equals(other);

        public override int GetHashCode() => (major << 16) | (minor << 8) | patch;

        public int CompareTo(GameVersion other)
        {
            if (major != other.major) return major.CompareTo(other.major);
            if (minor != other.minor) return minor.CompareTo(other.minor);
            return patch.CompareTo(other.patch);
        }

        public static bool operator ==(GameVersion left, GameVersion right) => left.Equals(right);

        public static bool operator !=(GameVersion left, GameVersion right) => !left.Equals(right);

        public static bool operator <(GameVersion left, GameVersion right) => left.CompareTo(right) < 0;

        public static bool operator >(GameVersion left, GameVersion right) => left.CompareTo(right) > 0;

        public static bool operator <=(GameVersion left, GameVersion right) => left.CompareTo(right) <= 0;

        public static bool operator >=(GameVersion left, GameVersion right) => left.CompareTo(right) >= 0;

        public override string ToString() => $"v{major}.{minor}.{patch}";
    }

    [Serializable]
    public class SavedGameData
    {
        public GameVersion GameVersion; public TimeStamp TimeStamp;
        public PlayTime PlayTime;

        public List<ItemSeed> ItemSeeds = new List<ItemSeed>();

        public SceneData CurrentScene;

        public GameState CurrentGameState;
        public int CurrentRoundIndex;
        public int CurrentTurnUnitID;

        public List<SurfaceInstance> ActiveSurfaces = new List<SurfaceInstance>();

        public bool HasGridData => CurrentScene.IsFixedScene;
        public SavedPartyRosterState PartyRosterState;

        public List<SavedUnitData> CurrentSceneUnitDatas = new List<SavedUnitData>();

        public List<SavedUnitData> OffSceneUnitDatas = new List<SavedUnitData>();

        public List<int> InitiativeSortedIDs = new List<int>();
        public List<int> ActiveQueueIDs = new List<int>();
        public List<int> WaitStackIDs = new List<int>();
        public List<int> CurrentActiveBlockIDs = new List<int>();
        public List<int> UnitsFinishedThisBlockIDs = new List<int>();

        [JsonConstructor]
        public SavedGameData()
        { }

        public SavedGameData(
            in GameVersion gameVersion, in TimeStamp timeStamp, in PlayTime playTime,
            List<ItemSeed> itemSeeds,
            in SceneData sceneData,
            GameState currentGameState, int currentRoundIndex, int currentTurnUnitID,
            SavedPartyRosterState savedPartyRosterState,
            List<SurfaceInstance> activeSurfaces,
            List<SavedUnitData> currentSceneUnitDatas, List<SavedUnitData> offSceneUnitDatas,
            FixedList512Bytes<int> initiative,
            FixedList512Bytes<int> queue,
            FixedList512Bytes<int> waitStack,
            FixedList512Bytes<int> activeBlock,
            FixedList512Bytes<int> finishedBlock)
        {
            GameVersion = gameVersion;
            TimeStamp = timeStamp;
            PlayTime = playTime;
            ItemSeeds = itemSeeds;
            CurrentScene = sceneData;

            CurrentGameState = currentGameState;
            CurrentRoundIndex = currentRoundIndex;
            CurrentTurnUnitID = currentTurnUnitID;

            PartyRosterState = savedPartyRosterState;
            CurrentSceneUnitDatas = currentSceneUnitDatas;
            OffSceneUnitDatas = offSceneUnitDatas;

            ActiveSurfaces = activeSurfaces;

            InitiativeSortedIDs = ConvertFixedList(initiative);
            ActiveQueueIDs = ConvertFixedList(queue);
            WaitStackIDs = ConvertFixedList(waitStack);
            CurrentActiveBlockIDs = ConvertFixedList(activeBlock);
            UnitsFinishedThisBlockIDs = ConvertFixedList(finishedBlock);
        }

        private List<int> ConvertFixedList(FixedList512Bytes<int> source)
        {
            var list = new List<int>(source.Length);
            for (int i = 0; i < source.Length; i++)
            {
                list.Add(source[i]);
            }
            return list;
        }
    }

    [Serializable]
    public class ItemSeed
    {
        public int ItemID;

        public int TemplateID;
        public List<int> AffixIDs;

        [JsonConstructor]
        public ItemSeed()
        { }

        public ItemSeed(int itemID, int templateID, List<int> affixIDs)
        {
            ItemID = itemID;
            TemplateID = templateID;
            AffixIDs = affixIDs;
        }
    }

    [Serializable]
    public class SavedUnitData
    {
        public int GlobalID;
        public int TemplateID;
        public int BattleID;
        public UnitFaction Faction;
        public UnitController Controller;

        public bool IsDead;

        public int CurrentHP;
        public int CurrentMovePoints;
        public int ActionPoints;
        public int BonusActionPoints;
        public int RemainingRetaliations;

        public int Initiative;
        public bool IsTurnActive;
        public bool HasWaitedThisRound;

        public StatCache StatsCache;
        public StatCache BaseStats;

        public int GridX;
        public int GridY;

        public ActionID AvailableActionFlags;

        public List<int> EquipmentUUIDs;

        public List<InventorySlotState> BackpackSlots;

        public List<UnitFactInstance> ActiveConditions;

        public List<SpellState> KnownSpells;

        public bool IsEmpty => BattleID == 0;

        [JsonConstructor]
        private SavedUnitData()
        { }

        public SavedUnitData(Unit unit, in UnitState unitState)
        {
            GlobalID = unit.globalID;
            TemplateID = unit.characterSheet.TemplateID;

            BattleID = unitState.battleID;
            IsDead = unitState.isDead;

            this.Faction = unitState.faction;
            this.Controller = unitState.controller;

            CurrentHP = unitState.currentHP;
            CurrentMovePoints = unitState.currentMovePoints;
            ActionPoints = unitState.actionPoints;
            BonusActionPoints = unitState.bonusActionPoints;
            RemainingRetaliations = unitState.remainingRetaliations;

            Initiative = unitState.initiative;
            IsTurnActive = unitState.isTurnActive;
            HasWaitedThisRound = unitState.hasWaitedThisRound;

            StatsCache = unitState.statsCache;
            BaseStats = unitState.baseStats;

            GridX = unitState.gridX;
            GridY = unitState.gridY;

            AvailableActionFlags = unitState.availableActionFlags;

            EquipmentUUIDs = new List<int>(unitState.equipmentUUIDs.Length);
            foreach (int item in unitState.equipmentUUIDs)
            {
                EquipmentUUIDs.Add(item);
            }

            BackpackSlots = new List<InventorySlotState>(unitState.backpackSlots.Length);
            foreach (InventorySlotState item in unitState.backpackSlots)
            {
                BackpackSlots.Add(item);
            }

            ActiveConditions = new List<UnitFactInstance>(unitState.activeConditions.Length);
            foreach (UnitFactInstance item in unitState.activeConditions)
            {
                ActiveConditions.Add(item);
            }

            KnownSpells = new List<SpellState>(unitState.knownSpells.Length);
            foreach (SpellState item in unitState.knownSpells)
            {
                KnownSpells.Add(item);
            }
        }
    }

    [Serializable]
    public class SavedPartyRosterState
    {
        public List<int> ActivePartyGlobalIDs;

        public int CurrentLeaderGlobalID;

        public PartyFormationMode CurrentFormation;

        public PartyState PartyState;

        public void AddMember(int globalID)
        {
            if (!ActivePartyGlobalIDs.Contains(globalID))
            {
                ActivePartyGlobalIDs.Add(globalID);
            }
        }

        public void RemoveMember(int globalID)
        {
            int index = ActivePartyGlobalIDs.IndexOf(globalID);
            if (index != -1)
            {
                ActivePartyGlobalIDs.RemoveAt(index);
            }
        }

        public bool IsLeader(int globalID)
        {
            return CurrentLeaderGlobalID == globalID;
        }

        [JsonConstructor]
        public SavedPartyRosterState()
        { }

        public SavedPartyRosterState(in PartyRosterState rosterState)
        {
            ActivePartyGlobalIDs = new List<int>(rosterState.ActivePartyGlobalIDs.Length);
            foreach (var id in rosterState.ActivePartyGlobalIDs)
            {
                ActivePartyGlobalIDs.Add(id);
            }
            CurrentLeaderGlobalID = rosterState.CurrentLeaderGlobalID;
            CurrentFormation = rosterState.CurrentFormation;
            PartyState = rosterState.PartyState;
        }
    }

    [Serializable]
    public struct SurfaceInstance
    {
        public SurfaceType SurfaceType;
        public int Duration;
        public int PosX => FlatIndex % GridPositionProcessor.CachedSharedData.SizeX;
        public int PosY => FlatIndex / GridPositionProcessor.CachedSharedData.SizeX;

        public int FlatIndex;

        public int SourceUnitID;

        public bool IsNatural => SourceUnitID <= 0;

        public SurfaceInstance(SurfaceType surfaceType, int duration, int posX, int posY, in SharedGridData gridData, int sourceUnitID = 0)
        {
            SurfaceType = surfaceType;
            Duration = duration;
            FlatIndex = GridPositionProcessor.GetFlatIndex(in gridData, posX, posY);
            SourceUnitID = sourceUnitID;
        }

        public SurfaceInstance(SurfaceType surfaceType, int duration, int flatIndex, int sourceUnitID = 0)
        {
            SurfaceType = surfaceType;
            Duration = duration;
            FlatIndex = flatIndex;
            SourceUnitID = sourceUnitID;
        }

        public SurfaceInstance(SurfaceType surfaceType, int duration, int2 pos, in SharedGridData gridData, int sourceUnitID = 0)
            : this(surfaceType, duration, pos.x, pos.y, in gridData, sourceUnitID)
        {
        }
    }
}