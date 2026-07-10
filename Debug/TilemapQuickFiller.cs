using UnityEngine;
using UnityEngine.Tilemaps;

public class TilemapQuickFiller : MonoBehaviour
{
    public Tilemap tilemap; public TileBase tile; public Vector3Int size = new Vector3Int(256, 256, 1);
    public Vector3Int startPos = new Vector3Int(0, 0, 0);

    [ContextMenu("执行填充")]
    public void FillMap()
    {
        BoundsInt area = new BoundsInt(startPos, size);
        TileBase[] tileArray = new TileBase[size.x * size.y];

        for (int i = 0; i < tileArray.Length; i++)
        {
            tileArray[i] = tile;
        }

        tilemap.SetTilesBlock(area, tileArray);
        Debug.Log($"成功铺设了 {size.x * size.y} 块瓦片！");
    }
}