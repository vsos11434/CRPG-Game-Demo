using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Unit))]
public class UnitExplorationMovement : MonoBehaviour
{
    [Header("移动表现设置")]
    public float moveSpeed = 5f;

    public bool IsMovingPhysically { get; private set; }
    private Unit unit;

    private void Awake()
    {
        unit = GetComponent<Unit>();
    }

    public Coroutine MoveTo(Node2D startNode, Node2D targetNode)
    {
        if (targetNode.floorHeight != startNode.floorHeight)
            return StartCoroutine(ClimbToNodeRoutine(targetNode));
        else
            return StartCoroutine(LerpToNodeRoutine(targetNode));
    }

    public void StopMovement(Coroutine routine)
    {
        if (routine != null) StopCoroutine(routine);
        IsMovingPhysically = false;
        unit.Presentation.SetWalkingState(false);
    }

    public IEnumerator LerpToNodeRoutine(Node2D targetNode)
    {
        IsMovingPhysically = true;
        unit.Presentation.SetWalkingState(true);

        Vector3 startPos = unit.transform.position;
        Vector3 targetWorldPos = TurnManager.Instance.grid.GetWorldPositionFromGrid(targetNode.gridX, targetNode.gridY);
        targetWorldPos.y += unit.Presentation.visualOffsetY;

        unit.Presentation.FaceDirection(targetWorldPos - startPos);
        float duration = Vector3.Distance(startPos, targetWorldPos) / moveSpeed;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            unit.transform.position = Vector3.Lerp(startPos, targetWorldPos, elapsed / duration);
            yield return null;
        }
        unit.transform.position = targetWorldPos;

        unit.Presentation.SetWalkingState(false);
        IsMovingPhysically = false;
    }

    public IEnumerator ClimbToNodeRoutine(Node2D targetNode)
    {
        IsMovingPhysically = true;
        Vector3 sourcePos = unit.transform.position;
        Vector3 targetPos = targetNode.worldPosition + new Vector3(0, unit.Presentation.visualOffsetY, 0);
        bool isGoingUp = targetPos.y > sourcePos.y; ;

        if (isGoingUp)
        {
            unit.Presentation.SetSortingLayerByFloor(targetNode.floorHeight);
            Vector3 edgePos = targetPos + Vector3.down * 1.0f;
            unit.Presentation.PlayClimbAnimation();
            float timer = 0;
            float duration = Vector3.Distance(sourcePos, edgePos) / moveSpeed;
            while (timer < duration)
            {
                timer += Time.deltaTime;
                unit.transform.position = Vector3.Lerp(sourcePos, edgePos, timer / duration);
                yield return null;
            }
            unit.Presentation.PlayClimbToTopAnimation();
            yield return new WaitForSeconds(0.1f);
            unit.Presentation.PlayEndClimbAnimation();
            unit.transform.position = targetPos;
        }
        else
        {
            unit.Presentation.PlayClimbAnimation();
            float timer = 0;
            float duration = Vector3.Distance(sourcePos, targetPos) / moveSpeed;
            while (timer < duration)
            {
                timer += Time.deltaTime;
                unit.transform.position = Vector3.Lerp(sourcePos, targetPos, timer / duration);
                yield return null;
            }
            unit.Presentation.SetSortingLayerByFloor(targetNode.floorHeight);
            unit.Presentation.PlayEndClimbAnimation();
        }
        IsMovingPhysically = false;
    }
}