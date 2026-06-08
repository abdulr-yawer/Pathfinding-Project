using UnityEngine;
using UnityEngine.Tilemaps;
using System.IO;

public class TilemapExporter : MonoBehaviour
{
    [SerializeField] private Tilemap tilemap;
    [SerializeField] private int tilePixelSize = 32;
    [SerializeField] private string outputPath = "Assets/MapExport.png";

    [ContextMenu("Export Tilemap")]
    public void ExportTilemap()
    {
        tilemap.CompressBounds();
        BoundsInt bounds = tilemap.cellBounds;

        int imageWidth = bounds.size.x * tilePixelSize;
        int imageHeight = bounds.size.y * tilePixelSize;

        Texture2D exportTexture = new Texture2D(imageWidth, imageHeight);

        // Fill with a default color for empty tiles
        Color[] clearPixels = new Color[imageWidth * imageHeight];
        for (int i = 0; i < clearPixels.Length; i++)
            clearPixels[i] = Color.black;
        exportTexture.SetPixels(clearPixels);

        for (int x = 0; x < bounds.size.x; x++)
        {
            for (int y = 0; y < bounds.size.y; y++)
            {
                Vector3Int tilemapPos = new Vector3Int(
                    bounds.min.x + x,
                    bounds.min.y + y,
                    0
                );

                TileBase tile = tilemap.GetTile(tilemapPos);

                if (tile is PathfindingTile pfTile && pfTile.sprite != null)
                {
                    Texture2D tileTexture = pfTile.sprite.texture;
                    Color[] tilePixels = tileTexture.GetPixels(
                        (int)pfTile.sprite.rect.x,
                        (int)pfTile.sprite.rect.y,
                        (int)pfTile.sprite.rect.width,
                        (int)pfTile.sprite.rect.height
                    );

                    // Get the tile color from the tilemap
                    Color tileColor = tilemap.GetColor(tilemapPos);

                    // Multiply each pixel by the tile color
                    for (int i = 0; i < tilePixels.Length; i++)
                    {
                        tilePixels[i] *= tileColor;
                    }

                    exportTexture.SetPixels(
                        x * tilePixelSize,
                        y * tilePixelSize,
                        tilePixelSize,
                        tilePixelSize,
                        tilePixels
                    );
                }
            }
        }

        exportTexture.Apply();

        byte[] pngData = exportTexture.EncodeToPNG();
        File.WriteAllBytes(outputPath, pngData);

        Debug.Log($"Tilemap exported to {outputPath} ({imageWidth}x{imageHeight}px)");

        DestroyImmediate(exportTexture);
    }
}