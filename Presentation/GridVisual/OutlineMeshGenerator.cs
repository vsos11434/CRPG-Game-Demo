using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

public enum OutlineAlignment
{ Center, Inside, Outside }

public static class OutlineMeshGenerator
{
    public static Mesh GenerateOutlineMesh(List<int2> path, float cellSize, int2 anchorGrid, float thickness, OutlineAlignment alignment, bool isInnerPath)
    {
        if (path == null || path.Count < 3) return null;

        List<Vector2> localPoints = new List<Vector2>(path.Count);
        foreach (int2 corner in path)
        {
            float dx = (corner.x - anchorGrid.x - 0.5f) * cellSize;
            float dy = (corner.y - anchorGrid.y - 0.5f) * cellSize;
            localPoints.Add(new Vector2(dx, dy));
        }

        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();
        int count = localPoints.Count;

        for (int i = 0; i < count; i++)
        {
            Vector2 p_prev = localPoints[(i - 1 + count) % count];
            Vector2 p_curr = localPoints[i];
            Vector2 p_next = localPoints[(i + 1) % count];

            Vector2 dirIn = (p_curr - p_prev).normalized;
            Vector2 dirOut = (p_next - p_curr).normalized;

            Vector2 nIn = new Vector2(-dirIn.y, dirIn.x);
            Vector2 nOut = new Vector2(-dirOut.y, dirOut.x);
            Vector2 miterNormal = (nIn + nOut).normalized;

            float miterFactor = 1.0f / Mathf.Max(Vector2.Dot(nIn, miterNormal), 0.1f);
            miterFactor = Mathf.Min(miterFactor, 3.0f);

            Vector2 outwardNormal = isInnerPath ? -miterNormal : miterNormal;

            Vector2 offsetVec = outwardNormal * miterFactor;
            Vector2 outerP, innerP;

            if (alignment == OutlineAlignment.Inside)
            {
                outerP = p_curr;
                innerP = p_curr - outwardNormal * miterFactor * thickness;
            }
            else if (alignment == OutlineAlignment.Outside)
            {
                outerP = p_curr + outwardNormal * miterFactor * thickness;
                innerP = p_curr;
            }
            else
            {
                outerP = p_curr + outwardNormal * miterFactor * (thickness * 0.5f);
                innerP = p_curr - outwardNormal * miterFactor * (thickness * 0.5f);
            }

            vertices.Add(new Vector3(outerP.x, outerP.y, 0));
            vertices.Add(new Vector3(innerP.x, innerP.y, 0));
        }

        for (int i = 0; i < count; i++)
        {
            int curO = i * 2, curI = i * 2 + 1;
            int nxtO = ((i + 1) % count) * 2, nxtI = ((i + 1) % count) * 2 + 1;
            triangles.Add(curO); triangles.Add(nxtO); triangles.Add(curI);
            triangles.Add(curI); triangles.Add(nxtO); triangles.Add(nxtI);
        }

        Mesh mesh = new Mesh { name = "OutlineMesh" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        return mesh;
    }
}