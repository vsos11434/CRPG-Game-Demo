using System.Collections.Generic;
using System.Runtime.CompilerServices;

public static class UnitRegistry
{
    private static int nextID = 1;
    private const int MAX_GLOBAL_UNITS = 4096; private const int UNIT_FACT_CAPACITY = 10;
    private static UnitState[] globalStates = new UnitState[MAX_GLOBAL_UNITS];

    private static Dictionary<int, Unit> avatarDict = new Dictionary<int, Unit>();

    public static int Register(Unit unit)
    {
        int id = nextID++;
        if (id >= MAX_GLOBAL_UNITS) throw new System.Exception("全局单位数量已达上限！");

        UnitState newState = new UnitState();
        newState.battleID = id;
        newState.actionPoints = unit.maxActionPoints;
        newState.bonusActionPoints = unit.maxBonusActionPoints;

        for (int i = 0; i < 7; i++) newState.equipmentUUIDs.Add(0);
        for (int i = 0; i < UNIT_FACT_CAPACITY; i++) newState.activeConditions.Add(new UnitFactInstance { unitFactID = 0 });

        globalStates[id] = newState;
        avatarDict[id] = unit;

        return id;
    }

    public static void Unregister(int id)
    {
        if (id > 0 && id < MAX_GLOBAL_UNITS)
        {
            globalStates[id] = new UnitState();
        }
        avatarDict.Remove(id);
    }

    public static ref UnitState GetState(int id)
    {
        if (id > 0 && id < MAX_GLOBAL_UNITS) return ref globalStates[id];
        return ref Unsafe.NullRef<UnitState>();
    }

    public static Dictionary<int, UnitState> GetAllStates()
    {
        var dict = new Dictionary<int, UnitState>();
        foreach (var kvp in avatarDict)
        {
            dict[kvp.Key] = globalStates[kvp.Key];
        }
        return dict;
    }

    public static Unit GetAvatar(int id) => avatarDict.TryGetValue(id, out var u) ? u : null;

    public static int GetIdByAvatar(Unit unit)
    {
        if (unit == null) return -1;
        foreach (var pair in avatarDict)
        {
            if (pair.Value == unit) return pair.Key;
        }
        return -1;
    }

    public static Unit GetAvatarByBattleID(int searchBattleID)
    {
        if (searchBattleID <= 0) return null;
        foreach (var avatar in avatarDict.Values)
        {
            if (avatar != null && avatar.battleID == searchBattleID) return avatar;
        }
        return null;
    }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetForPlayMode()
    {
        nextID = 1;
        avatarDict.Clear();
        System.Array.Clear(globalStates, 0, globalStates.Length);
    }

    public static void ForceRegisterWithSpecificID(Unit unit, int specificGlobalID)
    {
        if (specificGlobalID <= 0 || specificGlobalID >= MAX_GLOBAL_UNITS)
        {
            throw new System.Exception($"尝试强行注册非法的 Global ID: {specificGlobalID}");
        }

        if (specificGlobalID >= nextID)
        {
            nextID = specificGlobalID + 1;
        }

        globalStates[specificGlobalID] = new UnitState { battleID = unit.battleID };
        avatarDict[specificGlobalID] = unit;
    }
}