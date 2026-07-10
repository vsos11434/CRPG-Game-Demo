using CombatLogSystem;
using UnityEngine;

public class TooltipPresenter : MonoBehaviour
{
    private void OnEnable()
    {
        EventManager.OnLinkActivated += HandleLinkActivated;
    }

    private void OnDisable()
    {
        EventManager.OnLinkActivated -= HandleLinkActivated;
    }

    private async void HandleLinkActivated(string linkID, Vector2 screenPosition)
    {
        string[] parts = linkID.Split('_');
        if (parts.Length < 2) return;

        string command = parts[0];
        if (!int.TryParse(parts[1], out int id)) return;

        if (command == "Cam")
        {
            EventManager.TriggerCameraFocusRequested(id); return;
        }

        BaseTooltipData tooltipData = null;

        CombatLogEntryDTO entry = CombatLogHistorySystem.Instance.GetLogEntry(id);
        if (entry is ActionLogDTO actionLog)
        {
            switch (command)
            {
                case "Damage":
                    if (actionLog.DamageDetails.Count > 0) tooltipData = actionLog.DamageDetails[0];
                    break;

                case "Roll":
                    if (actionLog.RollDetails.Count > 0) tooltipData = actionLog.RollDetails[0];
                    break;

                case "Row":
                    break;
            }
        }

        if (tooltipData != null)
        {
            TooltipUIPanel tooltipUI = await UIManager.Instance.ShowAsync<TooltipUIPanel>();

            tooltipUI.SetData(tooltipData, screenPosition);
        }
    }
}