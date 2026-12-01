using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kiva.Workshop
{
    public sealed class WorkshopLayout : MonoBehaviour
    {
        [Tooltip("这个布局对应的关卡数据。")]
        [SerializeField] WorkshopLevel definition;
        [Tooltip("固定方块和可动方块的模板。")]
        [SerializeField] WorkshopBlock fixedBlock, movingBlock;
        [Tooltip("检查点、补给区和出口的预制体。")]
        [SerializeField] GameObject checkpointPrefab, supplyPrefab, exitPrefab;
        [Tooltip("出生点和检查点的位置。")]
        [SerializeField] Transform spawn, checkpoint;
        [Tooltip("补给区和出口的范围。")]
        [SerializeField] StageZone supply, exit;
        public WorkshopLevel Definition => definition;
        public Transform Spawn => spawn;
        public Transform Checkpoint => checkpoint;
        public StageZone Supply => supply;
        public StageZone Exit => exit;

        // Used by the editor and replay bench. The playable level is saved as nested prefab instances.
        public void Populate(WorkshopLevel source, Func<GameObject, Transform, GameObject> create)
        {
            definition = source;
            if (source.architecture) create(source.architecture, transform);
            Place(spawn, source.spawnFeet, source.spawnYaw);
            if (source.supplyZone.size.sqrMagnitude > 0)
            {
                checkpoint = create(checkpointPrefab, transform).transform;
                Place(checkpoint, source.checkpointFeet, source.checkpointYaw);
                supply = create(supplyPrefab, transform).GetComponent<StageZone>();
                SetZone(supply, source.supplyZone);
            }
            if (source.exitZone.size.sqrMagnitude > 0)
            {
                exit = create(exitPrefab, transform).GetComponent<StageZone>();
                SetZone(exit, source.exitZone);
            }
            // Regions are an authoring shortcut. A later entry paints over the same cell.
            var cells = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < source.fixedBricks.Length; i++)
            {
                var region = source.fixedBricks[i];
                foreach (var cell in new BoundsInt(region.start, region.size).allPositionsWithin)
                    cells[cell] = i;
            }

            foreach (var entry in cells)
            {
                var cell = entry.Key;
                var region = source.fixedBricks[entry.Value];
                int length = 1;
                if (!region.blockPrefab && source.maxFixedBlockLength > 1)
                {
                    // Split runs at chunk boundaries and wherever a later region painted over a cell.
                    int withinChunk = (cell.z - region.start.z) % source.maxFixedBlockLength;
                    if (withinChunk > 0 && cells.TryGetValue(cell - Vector3Int.forward, out int previous) && previous == entry.Value)
                        continue;
                    while (length < source.maxFixedBlockLength - withinChunk &&
                           cells.TryGetValue(cell + Vector3Int.forward * length, out int next) && next == entry.Value)
                        length++;
                }
                var prefab = region.blockPrefab ? region.blockPrefab : fixedBlock;
                var block = create(prefab.gameObject, transform).GetComponent<WorkshopBlock>();
                block.name = $"{region.label} ({cell.x},{cell.y},{cell.z})";
                var size = new Vector3(1, 1, length);
                block.transform.localPosition = ((Vector3)cell + size * .5f) * PaperTerrain.Cell;
                if (length > 1) block.transform.localScale = size;
                block.SetFaces(region.faces);
            }
            foreach (var loose in source.physicalBricks)
            {
                var block = create(movingBlock.gameObject, transform).GetComponent<WorkshopBlock>();
                block.name = loose.label;
                block.transform.localPosition = ((Vector3)loose.cell + Vector3.one * .5f) * PaperTerrain.Cell;
                block.GetComponent<Rigidbody>().mass = Mathf.Max(.1f, loose.mass);
                block.SetFaces(loose.faces);
            }
        }

        static void Place(Transform point, Vector3 feet, float yaw) =>
            point.SetLocalPositionAndRotation(feet, Quaternion.Euler(0, yaw, 0));

        static void SetZone(StageZone zone, Bounds bounds)
        {
            zone.transform.localPosition = bounds.center;
            zone.transform.localScale = bounds.size;
        }
    }
}
