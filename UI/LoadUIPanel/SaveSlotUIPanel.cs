using SaveSystem;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SaveSlotUIPanel : MonoBehaviour
{
    [Header("UI 绑定")]
    public LocalizedText indexText; public TMP_Text dateText; public TMP_Text playTimeText;

    [Header("队伍头像")]
    public Image[] partyPortraits;

    public event Action<int> OnSlotClicked;

    private int _currentSlotIndex;

    public void Setup(SaveHeader header)
    {
        _currentSlotIndex = header.SlotIndex;

        indexText.UpdateText(header.SlotIndex);
        dateText.text = header.SaveTime.ToString();
        playTimeText.text = header.PlayTime.ToString();

        for (int i = 0; i < partyPortraits.Length; i++)
        {
            if (i < header.PartyTemplateIDs.Count)
            {
                int templateID = header.PartyTemplateIDs[i];
                Unit prefab = UnitTemplateDatabase.GetPrefab(templateID);

                if (prefab != null)
                {
                    UnitPresentation presentation = prefab.GetComponent<UnitPresentation>();

                    if (presentation != null && presentation.turnOrderPortrait != null)
                    {
                        partyPortraits[i].sprite = presentation.turnOrderPortrait;
                        partyPortraits[i].gameObject.SetActive(true);
                    }
                    else
                    {
                        partyPortraits[i].gameObject.SetActive(false);
                    }
                }
                else
                {
                    partyPortraits[i].gameObject.SetActive(false);
                }
            }
            else
            {
                partyPortraits[i].gameObject.SetActive(false);
            }
        }
    }

    public void OnClick_Slot()
    {
        OnSlotClicked?.Invoke(_currentSlotIndex);
    }
}