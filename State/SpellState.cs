using System;
using System.Runtime.InteropServices;
using UnityEngine;

[Serializable]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct SpellState
{
    [SerializeField] private ushort _spellID;
    [SerializeField] private byte _currentCooldown;

    public int spellID
    {
        get => (int)_spellID;
        set => _spellID = (ushort)value;
    }

    public int currentCooldown
    {
        get => _currentCooldown;
        set => _currentCooldown = (byte)value;
    }

    public SpellState(int id)
    {
        _spellID = (ushort)id;
        _currentCooldown = 0;
    }

    public SpellState(int id, int cooldown)
    {
        _spellID = (ushort)id;
        _currentCooldown = (byte)cooldown;
    }

    public bool IsReady => _currentCooldown == 0;
}