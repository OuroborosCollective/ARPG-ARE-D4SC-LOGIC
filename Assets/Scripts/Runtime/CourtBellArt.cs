using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>Private mesh projection baked from the actual authored bell tower. No authority or save state.</summary>
    public sealed class CourtBellArt : ScriptableObject
    {
        public Mesh SourceMesh;
        public Mesh TowerWithoutBell;
        public Mesh Bell;
        public Vector3 Pivot;
        public Mesh[] Fragments;
        public const string ResourceKey = "ARE/CourtBell/Art";
        public const int BronzeSlot = 3;
        public const int BellTriangles = 435;
        public const int OtherBronzeTriangles = 153;

        public bool Valid => SourceMesh != null && TowerWithoutBell != null && Bell != null &&
            Fragments != null && Fragments.Length == 4 &&
            Fragments[0] != null && Fragments[1] != null && Fragments[2] != null && Fragments[3] != null;
    }
}
