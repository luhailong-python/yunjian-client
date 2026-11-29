using UnityEngine;

namespace Yunjian.Core
{
    /// <summary>
    /// Exact isometric projection contract matching OpenSC2K / 云间城记 art-pack-manifest.json:
    ///   - Large tile  : 512x256 px @ PPU 256 -> 2.0 x 1.0 Unity world units
    ///   - Medium tile : 256x128 px @ PPU 128 -> 2.0 x 1.0 Unity world units
    ///   - Small tile  : 128x64  px @ PPU  64 -> 2.0 x 1.0 Unity world units
    ///   - Elevation   : 192 px @ PPU 256 -> 0.75 Unity world units per level
    /// </summary>
    public static class IsometricGrid
    {
        public const float TileWidth = 2.0f;
        public const float TileHeight = 1.0f;
        public const float HalfTileWidth = TileWidth * 0.5f;   // 1.0f
        public const float HalfTileHeight = TileHeight * 0.5f; // 0.5f
        public const float ElevationStep = 0.75f;

        /// <summary>
        /// Converts tile grid coordinates (gx, gy) and integer elevation to 2D Unity world position.
        /// Increasing gx moves south-east; increasing gy moves south-west.
        /// </summary>
        public static Vector3 GridToWorld(float gx, float gy, int elevation = 0)
        {
            float wx = (gx - gy) * HalfTileWidth;
            float wy = -(gx + gy) * HalfTileHeight + elevation * ElevationStep;
            return new Vector3(wx, wy, 0f);
        }

        /// <summary>
        /// Returns the center world position for a footprint of (w x h) anchored at (gx, gy).
        /// </summary>
        public static Vector3 FootprintCenterToWorld(int gx, int gy, int footprintW, int footprintH, int elevation = 0)
        {
            float cx = gx + (footprintW - 1) * 0.5f;
            float cy = gy + (footprintH - 1) * 0.5f;
            return GridToWorld(cx, cy, elevation);
        }

        /// <summary>
        /// Exact inverse projection from 2D Unity world space (elevation 0 plane) to integer tile coordinates.
        /// </summary>
        public static Vector2Int WorldToGrid(Vector3 worldPos)
        {
            float a = worldPos.x / HalfTileWidth;
            float b = -worldPos.y / HalfTileHeight;
            float gx = (a + b) * 0.5f;
            float gy = (b - a) * 0.5f;
            return new Vector2Int(Mathf.RoundToInt(gx), Mathf.RoundToInt(gy));
        }

        /// <summary>
        /// Painter's algorithm sorting order for isometric depth.
        /// Higher (x + y) is closer to the camera and draws in front.
        /// </summary>
        public static int ComputeSortingOrder(int gx, int gy, int footprintW, int footprintH, int layerOffset)
        {
            int frontDepth = (gx + footprintW - 1) + (gy + footprintH - 1);
            return frontDepth * 20 + layerOffset;
        }
    }
}
