using UnityEngine;

namespace Kiva.Workshop
{
    public static class SurfaceKinds
    {
        public static SurfaceKind At(this BlockFaces faces, int side)
        {
            int bits = (int)faces;
            int low = (bits >> side) & 1;
            int high = (bits >> (side + 6)) & 1;
            int transparent = (bits >> (side + 12)) & 1;
            return (SurfaceKind)(low + 2 * high + 4 * transparent);
        }

        public static BlockFaces With(this BlockFaces faces, int side, SurfaceKind kind)
        {
            int low = 1 << side;
            int high = low << 6;
            int third = high << 6;
            int otherFaces = (int)faces & ~(low | high | third);
            int value = (int)kind;
            if ((value & 1) != 0) otherFaces |= low;
            if ((value & 2) != 0) otherFaces |= high;
            if ((value & 4) != 0) otherFaces |= third;
            return (BlockFaces)otherFaces;
        }

        public static string Label(this SurfaceKind kind) => kind switch
        {
            SurfaceKind.Rock => "岩石面",
            SurfaceKind.Plaster => "白面",
            SurfaceKind.Metal => "金属面",
            SurfaceKind.Crystal => "水晶面",
            SurfaceKind.Water => "清水面",
            SurfaceKind.Glass => "玻璃面",
            _ => throw new System.ArgumentOutOfRangeException(nameof(kind))
        };

        public static bool AllowsInstallation(this SurfaceKind kind) => kind == SurfaceKind.Plaster;
        public static bool IsTransparent(this SurfaceKind kind) => kind == SurfaceKind.Water || kind == SurfaceKind.Glass;
    }
}
