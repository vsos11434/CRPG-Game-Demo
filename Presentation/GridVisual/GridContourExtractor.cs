using System.Collections.Generic;
using Unity.Mathematics;

public static class GridContourExtractor
{
    private const int STATE_HOLE = 0; private const int STATE_SOLID = 1; private const int STATE_OUTER = 2;

    public class ContourResult
    {
        public List<List<int2>> OuterPaths = new List<List<int2>>();
        public List<List<int2>> InnerPaths = new List<List<int2>>();
    }

    private struct Edge
    {
        public int2 from;
        public int2 to;

        public Edge(int2 f, int2 t)
        { from = f; to = t; }
    }

    public static ContourResult ExtractContours(IEnumerable<Node2D> nodes)
    {
        ContourResult result = new ContourResult();
        if (nodes == null) return result;

        int minX = int.MaxValue, minY = int.MaxValue;
        int maxX = int.MinValue, maxY = int.MinValue;
        HashSet<int2> nodePositions = new HashSet<int2>();

        foreach (var node in nodes)
        {
            if (node == null) continue;
            int x = node.gridX;
            int y = node.gridY;
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
            nodePositions.Add(new int2(x, y));
        }

        if (nodePositions.Count == 0) return result;

        int width = maxX - minX + 3;
        int height = maxY - minY + 3;
        int[,] localGrid = new int[width, height];
        foreach (var pos in nodePositions)
        {
            localGrid[pos.x - minX + 1, pos.y - minY + 1] = STATE_SOLID;
        }

        Queue<int2> queue = new Queue<int2>();
        queue.Enqueue(new int2(0, 0));
        localGrid[0, 0] = STATE_OUTER;

        int[] dx = { 0, 0, -1, 1 };
        int[] dy = { -1, 1, 0, 0 };

        while (queue.Count > 0)
        {
            int2 curr = queue.Dequeue();
            for (int i = 0; i < 4; i++)
            {
                int nx = curr.x + dx[i];
                int ny = curr.y + dy[i];

                if (nx >= 0 && nx < width && ny >= 0 && ny < height)
                {
                    if (localGrid[nx, ny] == STATE_HOLE)
                    {
                        localGrid[nx, ny] = STATE_OUTER;
                        queue.Enqueue(new int2(nx, ny));
                    }
                }
            }
        }

        List<Edge> outerEdges = new List<Edge>();
        List<Edge> innerEdges = new List<Edge>();

        foreach (var pos in nodePositions)
        {
            int lx = pos.x - minX + 1;
            int ly = pos.y - minY + 1;

            int gx = pos.x;
            int gy = pos.y;

            int2 bl = new int2(gx, gy);
            int2 br = new int2(gx + 1, gy);
            int2 tl = new int2(gx, gy + 1);
            int2 tr = new int2(gx + 1, gy + 1);

            CheckAndAddEdge(localGrid[lx, ly - 1], outerEdges, innerEdges, br, bl); CheckAndAddEdge(localGrid[lx, ly + 1], outerEdges, innerEdges, tl, tr);
            CheckAndAddEdge(localGrid[lx - 1, ly], outerEdges, innerEdges, bl, tl);
            CheckAndAddEdge(localGrid[lx + 1, ly], outerEdges, innerEdges, tr, br);
        }

        result.OuterPaths = AssemblePaths(outerEdges);
        result.InnerPaths = AssemblePaths(innerEdges);

        return result;
    }

    private static void CheckAndAddEdge(int neighborState, List<Edge> outerList, List<Edge> innerList, int2 from, int2 to)
    {
        if (neighborState == STATE_OUTER)
        {
            outerList.Add(new Edge(from, to));
        }
        else if (neighborState == STATE_HOLE)
        {
            innerList.Add(new Edge(from, to));
        }
    }

    private static List<List<int2>> AssemblePaths(List<Edge> edges)
    {
        List<List<int2>> paths = new List<List<int2>>();
        if (edges.Count == 0) return paths;

        Dictionary<int2, List<Edge>> adjacency = new Dictionary<int2, List<Edge>>();
        foreach (var edge in edges)
        {
            if (!adjacency.ContainsKey(edge.from))
                adjacency[edge.from] = new List<Edge>();
            adjacency[edge.from].Add(edge);
        }

        HashSet<Edge> usedEdges = new HashSet<Edge>();

        foreach (var edge in edges)
        {
            if (usedEdges.Contains(edge)) continue;

            List<int2> currentPath = new List<int2>();
            Edge currentEdge = edge;

            while (true)
            {
                currentPath.Add(currentEdge.from);
                usedEdges.Add(currentEdge);

                if (adjacency.ContainsKey(currentEdge.to))
                {
                    Edge nextEdge = default;
                    bool found = false;
                    foreach (var next in adjacency[currentEdge.to])
                    {
                        if (!usedEdges.Contains(next))
                        {
                            nextEdge = next;
                            found = true;
                            break;
                        }
                    }

                    if (found)
                    {
                        currentEdge = nextEdge;
                    }
                    else
                    {
                        break;
                    }
                }
                else
                {
                    break;
                }
            }
            paths.Add(currentPath);
        }

        return paths;
    }
}