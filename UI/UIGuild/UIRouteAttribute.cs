using System;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class UIRouteAttribute : Attribute
{
    public UIContext Context { get; }
    public bool AutoOpen { get; }

    public UIRouteAttribute(UIContext context, bool autoOpen = true)
    {
        Context = context;
        AutoOpen = autoOpen;
    }
}