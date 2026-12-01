using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Kiva.Workshop
{
    [Serializable]
    public struct LooseBrick
    {
        public string label;
        public Vector3Int cell;
        [FormerlySerializedAs("white")] public BlockFaces faces;
        [Min(.1f)] public float mass;
    }
}
