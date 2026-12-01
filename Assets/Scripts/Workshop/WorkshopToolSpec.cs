using Kiva.Portals;

namespace Kiva.Workshop
{
    public readonly struct WorkshopToolSpec
    {
        public readonly string name;
        public readonly int slot;
        public readonly float radius;
        WorkshopToolSpec(string name, int slot, float radius) { this.name = name; this.slot = slot; this.radius = radius; }
        static readonly WorkshopToolSpec[] definitions = {
            new WorkshopToolSpec("时空枪", 0, WorkshopPortals.OuterRadius),
            new WorkshopToolSpec("弹弹菇", 2, .49f),
            new WorkshopToolSpec("风扇", 3, .53f)
        };
        public static WorkshopToolSpec For(WorkshopTool tool) => definitions[(int)tool];
        public static WorkshopToolSpec ForMount(int slot) => definitions[slot < 2 ? 0 : slot - 1];
        public static bool Owned(WorkshopGear gear, int i) => ((int)gear & (1 << i)) != 0;
    }
}
