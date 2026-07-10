using System;
using Unity.Burst;
using Unity.Collections;

public static class BitMath
{
    private static readonly int[] MultiplyDeBruijnBitPosition32 = new int[32]
    {
        0, 1, 28, 2, 29, 14, 24, 3, 30, 22, 20, 15, 25, 17, 4, 8,
        31, 27, 13, 23, 21, 19, 16, 7, 26, 12, 18, 6, 11, 5, 10, 9
    };

    private static readonly int[] MultiplyDeBruijnBitPosition8 = new int[8]
    {
        0, 1, 6, 2, 7, 5, 4, 3
    };

    private static readonly int[] MultiplyDeBruijnBitPosition16 = new int[16]
    {
        0, 1, 13, 2, 14, 8, 10, 3, 15, 12, 7, 9, 11, 6, 5, 4
    };

    #region 数学与位运算

    public static int GetTrailingZeroCount(uint v)
    {
        if (v == 0) return 32;

        uint lowestBit = v & (~v + 1);
        return MultiplyDeBruijnBitPosition32[(lowestBit * 0x077CB531U) >> 27];
    }

    public static bool IsSingleBit(uint mask)
    {
        return mask != 0 && (mask & (mask - 1)) == 0;
    }

    #endregion 数学与位运算

    #region 零 GC 迭代器 (Burst 兼容)

    public static FlagMaskEnumerator IterateFlags(uint mask)
    {
        return new FlagMaskEnumerator(mask);
    }

    public struct FlagMaskEnumerator
    {
        private uint _mask;

        public FlagMaskEnumerator(uint mask) : this()
        {
            _mask = mask;
        }

        public FlagMaskEnumerator GetEnumerator() => this;

        public uint Current { get; private set; }

        public bool MoveNext()
        {
            if (_mask == 0) return false;

            Current = _mask & (~_mask + 1);
            _mask &= (_mask - 1);

            return true;
        }
    }

    [BurstCompile]
    public static unsafe void GetActiveFlags<T>(T currentFlags, ref NativeList<T> resultList) where T : unmanaged, Enum
    {
        resultList.Clear();

        int size = sizeof(T);
        long flagsValue = 0;

        if (size == 1) flagsValue = *(byte*)&currentFlags;
        else if (size == 2) flagsValue = *(short*)&currentFlags;
        else if (size == 4) flagsValue = *(int*)&currentFlags;
        else if (size == 8) flagsValue = *(long*)&currentFlags;

        int maxBits = size * 8;

        for (int i = 0; i < maxBits; i++)
        {
            long bitValue = 1L << i;

            if ((flagsValue & bitValue) == bitValue)
            {
                T activeFlag = default;

                if (size == 1) { byte b = (byte)bitValue; *(byte*)&activeFlag = b; }
                else if (size == 2) { short s = (short)bitValue; *(short*)&activeFlag = s; }
                else if (size == 4) { int i32 = (int)bitValue; *(int*)&activeFlag = i32; }
                else { *(long*)&activeFlag = bitValue; }

                resultList.Add(activeFlag);
            }
        }
    }

    [BurstCompile]
    public static unsafe void GetActiveFlags<T>(T currentFlags, ref FixedList512Bytes<T> resultList) where T : unmanaged, Enum
    {
        resultList.Clear();

        int size = sizeof(T);
        long flagsValue = 0;

        if (size == 1) flagsValue = *(byte*)&currentFlags;
        else if (size == 2) flagsValue = *(short*)&currentFlags;
        else if (size == 4) flagsValue = *(int*)&currentFlags;
        else if (size == 8) flagsValue = *(long*)&currentFlags;

        int maxBits = size * 8;

        for (int i = 0; i < maxBits; i++)
        {
            long bitValue = 1L << i;

            if ((flagsValue & bitValue) == bitValue)
            {
                T activeFlag = default;

                if (size == 1) { byte b = (byte)bitValue; *(byte*)&activeFlag = b; }
                else if (size == 2) { short s = (short)bitValue; *(short*)&activeFlag = s; }
                else if (size == 4) { int i32 = (int)bitValue; *(int*)&activeFlag = i32; }
                else { *(long*)&activeFlag = bitValue; }

                resultList.Add(activeFlag);
            }
        }
    }

    [BurstCompile]
    public static unsafe bool HasFlag<T>(T flags, T flagToCheck) where T : unmanaged, Enum
    {
        int size = sizeof(T);
        if (size == 1) return (*(byte*)&flags & *(byte*)&flagToCheck) == *(byte*)&flagToCheck;
        if (size == 2) return (*(short*)&flags & *(short*)&flagToCheck) == *(short*)&flagToCheck;
        if (size == 4) return (*(int*)&flags & *(int*)&flagToCheck) == *(int*)&flagToCheck;
        if (size == 8) return (*(long*)&flags & *(long*)&flagToCheck) == *(long*)&flagToCheck;
        return false;
    }

    #endregion 零 GC 迭代器 (Burst 兼容)
}