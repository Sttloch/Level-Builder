using UnityEngine;

namespace LevelBuilder
{
    /// <summary>Marks the saved object a floor was converted into (ProBuilder). Found by floor id, not by name.</summary>
    [DisallowMultipleComponent]
    public class ConvertedFloorMarker : MonoBehaviour
    {
        public string floorId;
    }
}
