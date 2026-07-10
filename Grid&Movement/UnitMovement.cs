using System.Collections;
using UnityEngine;

public class UnitMovement : MonoBehaviour
{
    [Header("爬梯配置")]
    public float climbSpeed = 2.0f;

    public float speed = 5f;
    private Animator animator;
    private Coroutine moveCoroutine;

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public IEnumerator ForceSlide(Vector3 start, Vector3 end, float duration)
    {
        float elapsed = 0;
        while (elapsed < duration)
        {
            transform.position = Vector3.Lerp(start, end, elapsed / duration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        transform.position = end;
    }

    public IEnumerator ForceParabolicFlight(Vector3 start, Vector3 end, float duration, float arcHeight = 1.0f)
    {
        float elapsed = 0;
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            Vector3 midPoint = (start + end) / 2;
            midPoint.y += arcHeight;

            Vector3 m1 = Vector3.Lerp(start, midPoint, t);
            Vector3 m2 = Vector3.Lerp(midPoint, end, t);
            transform.position = Vector3.Lerp(m1, m2, t);

            elapsed += Time.deltaTime;
            yield return null;
        }
        transform.position = end;
    }
}