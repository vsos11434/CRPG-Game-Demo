using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

[BurstCompile]
public struct ActionExecutingJob : IJobParallelFor
{
    [NativeDisableUnsafePtrRestriction]
    public unsafe AINode* ParentNodes;

    [WriteOnly]
    [NativeDisableParallelForRestriction]
    public NativeArray<long> TelemetryTicks;

    [ReadOnly]
    public NativeArray<int> ActionToParentIndex;

    [ReadOnly]
    public NativeArray<ActionPayload> ActionsToExecute;

    [ReadOnly]
    public GlobalData GlobalData;

    [ReadOnly]
    public UnitFaction AIFaction;

    [ReadOnly]
    public AIEvaluationConfig AIEvaluationConfig;

    [NativeDisableUnsafePtrRestriction]
    public unsafe AINode* OutputNodes;

    public void Execute(int index)
    {
        int parentIdx = ActionToParentIndex[index];
        ActionPayload payload = ActionsToExecute[index];

        ref readonly SharedGridData GridData = ref GlobalData.GridData;
        ref readonly SharedItemDB ItemDB = ref GlobalData.ItemDB;
        ref readonly NativeHashMap<int, UnitFactData> UnitFactMap = ref GlobalData.UnitFactMap;
        ref readonly NativeArray<SurfaceData> SurfaceLookup = ref GlobalData.SurfaceLookup;

        unsafe
        {
            AINode parentNode = ParentNodes[parentIdx];

            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            parentNode.state.CopyTo(ref OutputNodes[index].state, true);
            long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
            TelemetryTicks[index * 4 + 0] = t1 - t0;

            ref BattleState nextState = ref OutputNodes[index].state;
            ref UnitState unitState = ref nextState.GetUnitState(payload.SourceUnitID);
            FixedList512Bytes<ActionPayload> nextHistory = parentNode.actionHistory;

            FixedList32Bytes<float> chances = new FixedList32Bytes<float>();

            if (payload.SourceGridPos.x != payload.TargetGridPos.x || payload.SourceGridPos.y != payload.TargetGridPos.y)
            {
                int2 currentPos = new int2(unitState.gridX, unitState.gridY);
                ActionPayload movePayload = new ActionPayload(payload.SourceUnitID, payload.SourceGridPos, currentPos, 0, ActionID.Move);

                UnitActionPipeline.ProcessAction(ref nextState, in movePayload, in GlobalData, ref chances);
            }

            if (unitState.IsEmpty || unitState.isDead)
            {
                OutputNodes[index].score = float.MinValue;
                OutputNodes[index].isTerminal = true;

                TelemetryTicks[index * 4 + 1] = 0;
                TelemetryTicks[index * 4 + 2] = 0;
                TelemetryTicks[index * 4 + 3] = (long)payload.ActionID;
            }

            if (nextState.currentTurnUnitID != payload.SourceUnitID)
            {
                TurnLifecycleProcessor.TryManualSwitchFocus(ref nextState, payload.SourceUnitID);
            }

            long t2 = System.Diagnostics.Stopwatch.GetTimestamp();

            chances.Clear();
            UnitActionPipeline.ProcessAction(ref nextState, in payload, in GlobalData, ref chances);

            long t3 = System.Diagnostics.Stopwatch.GetTimestamp();
            TelemetryTicks[index * 4 + 1] = t3 - t2;
            long t4 = System.Diagnostics.Stopwatch.GetTimestamp();

            float nextScore = AIBoardEvaluator.GetAdvantageScore(nextState, AIFaction, in UnitFactMap, in ItemDB, in AIEvaluationConfig);
            float finalNextScore = 0f;

            for (int i = 0; i < chances.Length; i++)
            {
                finalNextScore += nextScore * (chances[i] / chances.Length);
            }

            long t5 = System.Diagnostics.Stopwatch.GetTimestamp();
            TelemetryTicks[index * 4 + 2] = t5 - t4;
            TelemetryTicks[index * 4 + 3] = (long)payload.ActionID;

            nextHistory.Add(payload);

            OutputNodes[index].score = finalNextScore;
            OutputNodes[index].actionHistory = nextHistory;
            OutputNodes[index].isTerminal = false;
        }
    }
}