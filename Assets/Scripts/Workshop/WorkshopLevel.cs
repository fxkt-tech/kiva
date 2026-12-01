using System;
using UnityEngine;

namespace Kiva.Workshop
{
    [CreateAssetMenu(menuName = "纸坊/关卡")]
    public sealed class WorkshopLevel : ScriptableObject
    {
        public string stageId;

        public string title, description;
        public string locationName;
        public GameObject architecture;
        public Material skybox;
        [Min(1), Tooltip("同一区域内沿 Z 轴可合并的标准固定方块数。自定义预设始终逐格放置。")]
        public int maxFixedBlockLength = 1;
        public BrickRegion[] fixedBricks = Array.Empty<BrickRegion>();
        public LooseBrick[] physicalBricks = Array.Empty<LooseBrick>();
        public Vector3 spawnFeet, checkpointFeet, exitFeet;
        public float spawnYaw, checkpointYaw;
        public Bounds supplyZone, exitZone;
        public WorkshopGear startingGear = WorkshopGear.Gun, supplyGear;
        public string entryHint, supplyHint, retryHint;
    }
}
