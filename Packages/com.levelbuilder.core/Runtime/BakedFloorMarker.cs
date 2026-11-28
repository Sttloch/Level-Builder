using UnityEngine;

namespace LevelBuilder
{
    /// <summary>Marks the saved object a floor was baked into (meshes saved as assets). Found by floor id, not by name.</summary>
    [DisallowMultipleComponent]
    public class BakedFloorMarker : MonoBehaviour
    {
        public string floorId;
    }
}
