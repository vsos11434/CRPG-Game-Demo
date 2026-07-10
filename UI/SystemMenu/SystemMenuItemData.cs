using System;

[Serializable]
public struct SystemMenuItemData
{
    public MenuActionType ActionType;
    public string LocalizationKey;
    public bool IsInteractable;

    public SystemMenuItemData(MenuActionType menuActionType, string textKey, bool isInteractable)
    {
        ActionType = menuActionType;
        LocalizationKey = textKey;
        IsInteractable = isInteractable;
    }
}

public enum MenuActionType
{
    SaveGame = 1,
    LoadGame = 2,
    Settings = 3,
    CloseMenu = 4,
    ReturnToTitle = 5,
    ExitGame = 6,
}