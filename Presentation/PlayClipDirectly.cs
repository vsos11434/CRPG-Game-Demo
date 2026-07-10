using UnityEngine;
using UnityEngine.Playables;

[RequireComponent(typeof(Animator))]
[ExecuteAlways]
public class PlayClipDirectly : MonoBehaviour
{
    [Header("把 Animation Clip 拖到这里")]
    public AnimationClip targetClip;

    [Header("生命周期控制")]
    [Tooltip("是否在动画播放结束后自动销毁此 GameObject？(适合一次性升级特效)")]
    public bool destroyAfterPlay = false;

    private PlayableGraph playableGraph;

    private void OnEnable()
    {
        if (targetClip != null)
        {
            AnimationPlayableUtilities.PlayClip(GetComponent<Animator>(), targetClip, out playableGraph);

            if (Application.isPlaying)
            {
                if (destroyAfterPlay)
                {
                    Destroy(gameObject, targetClip.length);
                }
            }
            else if (playableGraph.IsValid())
            {
                playableGraph.Evaluate(0f);
            }
        }
    }

    private void OnDisable()
    {
        if (playableGraph.IsValid())
        {
            playableGraph.Destroy();
        }
    }
}