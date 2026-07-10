using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

[Serializable]
public struct DiceFormula
{
    [SerializeField] private sbyte _count;
    [SerializeField] private sbyte _sides;
    [SerializeField] private sbyte _bonus;
    [SerializeField] private sbyte _advantage;

    public int Count
    {
        get => _count;
        set => _count = (sbyte)Math.Clamp(value, sbyte.MinValue, sbyte.MaxValue);
    }

    public int Sides
    {
        get => _sides;
        set => _sides = (sbyte)Math.Clamp(value, sbyte.MinValue, sbyte.MaxValue);
    }

    public int Bonus
    {
        get => _bonus;
        set => _bonus = (sbyte)Math.Clamp(value, sbyte.MinValue, sbyte.MaxValue);
    }

    public int Advantage
    {
        get => _advantage;
        set => _advantage = (sbyte)Math.Clamp(value, sbyte.MinValue, sbyte.MaxValue);
    }

    public DiceFormula(int count, int sides, int bonus = 0, int advantage = 0)
    {
        _count = (sbyte)Math.Clamp(count, sbyte.MinValue, sbyte.MaxValue);
        _sides = (sbyte)Math.Clamp(sides, sbyte.MinValue, sbyte.MaxValue);
        _bonus = (sbyte)Math.Clamp(bonus, sbyte.MinValue, sbyte.MaxValue);
        _advantage = (sbyte)Math.Clamp(advantage, sbyte.MinValue, sbyte.MaxValue);
    }
}

public static class Dice
{
    [ThreadStatic] private static System.Random _threadRng;
    private static System.Random ThreadRng => _threadRng ??= new System.Random(Guid.NewGuid().GetHashCode());

    private static readonly Dictionary<string, float> averageDiceCache = new Dictionary<string, float>();
    private static readonly Dictionary<(int, int, int), float> advantageExpectationCache = new Dictionary<(int, int, int), float>();

    #region 期望值计算

    public static float GetAverageDiceValue(int count, int sides, int bonus = 0)
    {
        if (count <= 0 || sides <= 0) return bonus;
        return (count * (sides + 1f) / 2f) + bonus;
    }

    #endregion 期望值计算

    #region 掷骰方法

    public static int Roll(int count, int sides, bool isSimulation = false)
    {
        if (count <= 0 || sides <= 0) return 0;

        if (isSimulation)
        {
            return Mathf.FloorToInt(GetAverageDiceValue(count, sides));
        }

        int total = 0;
        for (int i = 0; i < count; i++)
        {
            total += ThreadRng.Next(1, sides + 1);
        }
        return total;
    }

    public static float Roll(DiceFormula formula, bool isSimulation = false)
    {
        if (formula.Count <= 0 || formula.Sides <= 0) return formula.Bonus;

        if (isSimulation)
        {
            float expectedDiceSum = EvaluateAdvantageExpectation(formula.Count, formula.Sides, formula.Advantage);
            return expectedDiceSum + formula.Bonus;
        }
        else
        {
            int bestTotal = formula.Advantage >= 0 ? 0 : int.MaxValue;
            int rollsCount = 1 + Mathf.Abs(formula.Advantage);
            for (int i = 0; i < rollsCount; i++)
            {
                int currentGroupTotal = 0;

                for (int j = 0; j < formula.Count; j++)
                {
                    currentGroupTotal += ThreadRng.Next(1, formula.Sides + 1);
                }

                if (formula.Advantage >= 0)
                    bestTotal = Mathf.Max(bestTotal, currentGroupTotal);
                else
                    bestTotal = Mathf.Min(bestTotal, currentGroupTotal);
            }

            return bestTotal + formula.Bonus;
        }
    }

    #endregion 掷骰方法

    #region 概率与期望核心算法

    private static float EvaluateAdvantageExpectation(int count, int sides, int advantage)
    {
        if (advantage == 0) return count * (sides + 1f) / 2f;

        var cacheKey = (count, sides, advantage);
        if (advantageExpectationCache.TryGetValue(cacheKey, out float cachedValue))
        {
            return cachedValue;
        }

        int maxVal = count * sides;

        float[] pmf = new float[maxVal + 1];
        float[] nextPmf = new float[maxVal + 1];
        pmf[0] = 1f;

        for (int c = 0; c < count; c++)
        {
            Array.Clear(nextPmf, 0, nextPmf.Length);
            for (int v = 0; v <= maxVal; v++)
            {
                if (pmf[v] > 0)
                {
                    for (int s = 1; s <= sides; s++)
                    {
                        if (v + s <= maxVal)
                            nextPmf[v + s] += pmf[v] / sides;
                    }
                }
            }

            float[] temp = pmf;
            pmf = nextPmf;
            nextPmf = temp;
        }

        float[] cdf = new float[maxVal + 1];
        cdf[0] = pmf[0];
        for (int i = 1; i <= maxVal; i++) cdf[i] = cdf[i - 1] + pmf[i];

        int n = Mathf.Abs(advantage) + 1;
        float expectedMax = 0f;
        for (int x = count; x <= maxVal; x++)
        {
            float probMaxIsX = Mathf.Pow(cdf[x], n) - Mathf.Pow(cdf[x - 1], n);
            expectedMax += x * probMaxIsX;
        }

        float finalExpectation = advantage > 0 ? expectedMax : (count * (sides + 1f) - expectedMax);

        advantageExpectationCache[cacheKey] = finalExpectation;
        return finalExpectation;
    }

    public static float GetFaceProbability(int count, int sides, int advantage, int targetFaceTotal)
    {
        int maxVal = count * sides;
        if (targetFaceTotal < count || targetFaceTotal > maxVal) return 0f;

        if (count == 1)
        {
            if (advantage == 0) return 1f / sides;

            int n = math.abs(advantage) + 1;
            float sidesF = sides;

            if (advantage > 0)
            {
                return math.pow(targetFaceTotal / sidesF, n) - math.pow((targetFaceTotal - 1) / sidesF, n);
            }
            else
            {
                int flippedFace = sides - targetFaceTotal + 1;
                return math.pow(flippedFace / sidesF, n) - math.pow((flippedFace - 1) / sidesF, n);
            }
        }

        var pmf = new NativeArray<float>(maxVal + 1, Allocator.Temp);
        var nextPmf = new NativeArray<float>(maxVal + 1, Allocator.Temp);

        pmf[0] = 1f;

        for (int c = 0; c < count; c++)
        {
            for (int i = 0; i < nextPmf.Length; i++) nextPmf[i] = 0f;

            for (int v = 0; v <= maxVal; v++)
            {
                if (pmf[v] > 0)
                {
                    for (int s = 1; s <= sides; s++)
                    {
                        if (v + s <= maxVal)
                            nextPmf[v + s] += pmf[v] / sides;
                    }
                }
            }

            pmf.CopyFrom(nextPmf);
        }

        float resultProb = 0f;

        if (advantage == 0)
        {
            resultProb = pmf[targetFaceTotal];
        }
        else
        {
            float cdfPrev = 0f;
            float cdfCurrent = 0f;

            for (int i = 0; i <= targetFaceTotal; i++)
            {
                if (i == targetFaceTotal - 1) cdfPrev = cdfCurrent + pmf[i];
                cdfCurrent += pmf[i];
            }

            int nDice = math.abs(advantage) + 1;

            if (advantage > 0)
            {
                resultProb = math.pow(cdfCurrent, nDice) - math.pow(cdfPrev, nDice);
            }
            else
            {
                float pAllAboveOrEqualCurrent = 1f - cdfPrev;
                float pAllAboveOrEqualNext = 1f - cdfCurrent;

                resultProb = math.pow(pAllAboveOrEqualCurrent, nDice) - math.pow(pAllAboveOrEqualNext, nDice);
            }
        }

        pmf.Dispose();
        nextPmf.Dispose();

        return resultProb;
    }

    #endregion 概率与期望核心算法
}