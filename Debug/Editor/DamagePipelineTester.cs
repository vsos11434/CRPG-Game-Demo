using System.Diagnostics;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class DamagePipelineTester : EditorWindow
{
    private int attackerID;
    private int defenderID;
    private Vector2 scrollPos;

    [MenuItem("Tools/Combat Systems/Damage Pipeline Tester")]
    [Conditional("UNITY_EDITOR")]
    public static void ShowWindow()
    {
        GetWindow<DamagePipelineTester>("Damage Pipeline Tester");
    }

    [Conditional("UNITY_EDITOR")]
    private void OnGUI()
    {
        GUILayout.Label("Runtime Combat Simulation", EditorStyles.boldLabel);

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Enter Play Mode to access TurnManager and RealBattleState.", MessageType.Warning);
            return;
        }

        if (TurnManager.Instance == null || !TurnManager.Instance.RealBattleState.IsAllocated)
        {
            EditorGUILayout.HelpBox("Waiting for TurnManager and BattleState allocation...", MessageType.Info);
            return;
        }

        EditorGUILayout.Space();
        DrawUnitSelectors();

        EditorGUILayout.Space();
        if (GUILayout.Button("Execute Main Hand Attack (Simulation)", GUILayout.Height(40)))
        {
            RunSimulation();
        }
    }

    [Conditional("UNITY_EDITOR")]
    private void DrawUnitSelectors()
    {
        ref BattleState state = ref TurnManager.Instance.RealBattleState;

        attackerID = EditorGUILayout.IntField("Attacker Battle ID", attackerID);
        defenderID = EditorGUILayout.IntField("Defender Battle ID", defenderID);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Auto-Grab First 2 Units"))
        {
            int found = 0;
            for (int i = 0; i < state.unitStates.Length; i++)
            {
                if (!state.unitStates[i].IsEmpty && !state.unitStates[i].isDead)
                {
                    if (found == 0) attackerID = state.unitStates[i].battleID;
                    else if (found == 1) defenderID = state.unitStates[i].battleID;

                    found++;
                    if (found >= 2) break;
                }
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    [Conditional("UNITY_EDITOR")]
    private void RunSimulation()
    {
        ref BattleState realState = ref TurnManager.Instance.RealBattleState;

        if (!realState.IsValidBattleID(attackerID) || !realState.IsValidBattleID(defenderID))
        {
            Debug.LogError("[Tester] Invalid Attacker or Defender ID.");
            return;
        }

        BattleState simState = realState.Clone(asSimulation: true);

        try
        {
            ref UnitState attackerState = ref simState.GetUnitState(attackerID);

            int weaponUUID = CombatItemProcessor.GetEquipmentID(ref attackerState, EquipmentSlotIndex.MAIN_HAND);
            ItemInstance weapon = RuntimeItemManager.GetItem(weaponUUID);
            DamageSourceFlags sourceFlags = weapon != null ? weapon.GetSupportedAttackSources() : DamageSourceFlags.Melee;

            DamageIntent intent = CombatCalculator.CreateAttackIntent(ref simState, attackerID, defenderID, weapon, sourceFlags);

            PrintCombatReport(intent, weaponUUID);
        }
        finally
        {
            simState.Dispose();
        }
    }

    [Conditional("UNITY_EDITOR")]
    private void PrintCombatReport(DamageIntent intent, int weaponUUID)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"<b><color=#00FFFF>--- Combat Simulation Report ---</color></b>");
        sb.AppendLine($"<b>Attacker:</b> {intent.DirectSourceID} | <b>Defender:</b> {intent.TargetID} | <b>Weapon UUID:</b> {weaponUUID}");

        sb.AppendLine($"<b>Hit Result:</b> {(intent.IsEvaded ? "Evaded" : intent.IsGlance ? "Glance" : "Direct Hit")}");
        sb.AppendLine($"<b>Lethal Blow:</b> {intent.IsLethal}");

        sb.AppendLine("\n<b>[Base Damage Bundle]</b>");
        for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
        {
            DamageType dt = DamageTypeUtility.AllValidTypes[i];
            int dmg = intent.BaseDamageBundle.Damages[i];
            if (dmg > 0) sb.AppendLine($"- {dt}: {dmg}");
        }

        sb.AppendLine("\n<b>[Final Damage Bundle]</b>");
        int totalDmg = 0;
        for (int i = 0; i < DamageTypeUtility.ValidTypeCount; i++)
        {
            DamageType dt = DamageTypeUtility.AllValidTypes[i];
            if (intent.FinalDamageBundle.IsTypeVetoed(dt))
            {
                sb.AppendLine($"- {dt}: VETOED (Immune)");
                continue;
            }
            int dmg = intent.FinalDamageBundle.Damages[i];
            if (dmg > 0)
            {
                sb.AppendLine($"- {dt}: {dmg}");
                totalDmg += dmg;
            }
        }
        sb.AppendLine($"<b>Total Expected Damage Applied:</b> {totalDmg}");

        Debug.Log(sb.ToString());
    }
}