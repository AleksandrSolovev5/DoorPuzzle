using System;
using UnityEngine;

namespace DoorPuzzle.EditorGeneration
{
    // This asset and the generator live under Editor and never enter an Android build.
    public sealed class PuzzleBank : ScriptableObject
    {
        public const int AlgorithmVersion = 1;
        public int Version = AlgorithmVersion;
        public int BaseSeed;
        public int VariantsPerStage;
        public Variant[] Variants;
        public PuzzleCatalog[] Campaigns;

        [Serializable]
        public sealed class Variant
        {
            public int Stage;
            public int Seed;
            public int Rooms;
            public int Doors;
            public int OneWayDoors;
            public int BranchingRooms;
            public int WinningStarts;
            public string Fingerprint;
            public PuzzleBoard Prefab;
        }
    }
}
