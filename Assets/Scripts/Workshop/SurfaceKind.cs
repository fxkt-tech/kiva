using UnityEngine;

namespace Kiva.Workshop
{
    public enum SurfaceKind
    {
        [InspectorName("岩石面")] Rock,
        [InspectorName("白面")] Plaster,
        [InspectorName("金属面")] Metal,
        [InspectorName("水晶面")] Crystal,
        [InspectorName("清水面")] Water,
        [InspectorName("玻璃面")] Glass
    }
}
