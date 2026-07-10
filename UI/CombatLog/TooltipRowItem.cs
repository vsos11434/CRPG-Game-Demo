using TMPro;
using UnityEngine;

namespace CombatLogSystem
{
    public class TooltipRowItem : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI leftText;
        [SerializeField] private TextMeshProUGUI rightText;

        public void SetContent(string left, string right)
        {
            leftText.text = left;
            rightText.text = right;
        }

        public void SetColor(Color color)
        {
            leftText.color = color;
            rightText.color = color;
        }
    }
}