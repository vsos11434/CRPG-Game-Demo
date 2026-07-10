using System;

[Flags]
public enum UIContext
{
    None = 0,
    Global = 1 << 0, Exploration = 1 << 1, Combat = 1 << 2, Dialogue = 1 << 3
}