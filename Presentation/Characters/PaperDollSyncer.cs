using UnityEngine;
using UnityEngine.U2D.Animation;

public class PaperDollSyncer : MonoBehaviour
{
    [Header("主干 (动画机真正控制的部位)")]
    public SpriteRenderer masterRenderer;

    [Header("需要同步的子部件 (衣服、帽子等)")]
    public SpriteResolver[] slaveResolvers;

    private string lastFrameName = "";

    private void LateUpdate()
    {
        if (masterRenderer.sprite == null) return;

        string currentFrameName = masterRenderer.sprite.name;

        if (currentFrameName != lastFrameName)
        {
            lastFrameName = currentFrameName;

            foreach (var slave in slaveResolvers)
            {
                if (slave != null)
                {
                    string currentCategory = slave.GetCategory();
                    if (string.IsNullOrEmpty(currentCategory)) continue;

                    slave.SetCategoryAndLabel(currentCategory, currentFrameName);
                }
            }
        }
    }
}