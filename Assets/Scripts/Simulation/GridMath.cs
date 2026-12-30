using UnityEngine;

// Grid cells to world positions and back. One cell is one metre, x is world X and y is world Z.
public static class GridMath
{
    public static Vector2Int GetCell(Vector3 point) => new(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));

    public static Vector3 GetCenter(Vector2Int cell) => new(cell.x + 0.5f, 0f, cell.y + 0.5f);

    // size is the one after turning
    public static Vector3 GetCenter(Vector2Int position, Vector2Int size) =>
        new(position.x + size.x * 0.5f, 0f, position.y + size.y * 0.5f);

    // cell and size belong to the unturned building. Rotation is in clockwise quarter turns,
    // position is the bottom left cell after turning.
    public static Vector2Int ToWorldCell(Vector2Int cell, Vector2Int size, int rotation, Vector2Int position)
    {
        for (int turn = 0; turn < rotation; turn++)
        {
            cell = new Vector2Int(cell.y, size.x - 1 - cell.x);
            size = new Vector2Int(size.y, size.x);
        }
        return position + cell;
    }

    public static Quaternion GetTurn(int rotation) => Quaternion.Euler(0f, rotation * 90f, 0f);
}
