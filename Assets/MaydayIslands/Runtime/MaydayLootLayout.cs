using System;
using UnityEngine;

namespace Mayday
{
    [Serializable]
    public sealed class MaydayLootRegion
    {
        public string islandId;
        public int homeIsland;
        public bool small;
        public Vector3[] points;
    }

    // Grounded, obstacle-free candidate positions baked from the actual scene terrain.
    // A new journey selects a subset; a saved journey keeps its exact ItemState positions.
    public sealed class MaydayLootLayout : ScriptableObject
    {
        public string environmentVersion;
        public MaydayLootRegion[] regions;
        public const string ResourcePath="Environment/LootLayout";
    }
}
