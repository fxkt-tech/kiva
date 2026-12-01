using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Kiva.Workshop
{
    [Serializable]
    public struct BrickRegion
    {
        public string label;
        public Vector3Int start, size;
        [FormerlySerializedAs("white")] public BlockFaces faces;
        [Tooltip("留空时使用关卡的标准固定方块。")] public WorkshopBlock blockPrefab;
    }
}
