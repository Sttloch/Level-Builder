using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelBuilder
{
    /// <summary>Holds the serialized building data. Generated meshes are rebuilt from it and never saved.</summary>
    [ExecuteAlways, SelectionBase, DisallowMultipleComponent]
    public class Building : MonoBehaviour
    {
        public BuildingData data = new BuildingData();
        public int activeFloor;
        public MaterialLibrary library;
        /// <summary>Ids of floors converted to editable meshes (ProBuilder): the renderer no longer generates them.</summary>
        public List<string> convertedFloors = new List<string>();
        /// <summary>Baked: meshes saved as assets in saved copies; the renderer no longer generates anything.</summary>
        public bool baked;
        /// <summary>Asset folder of the last bake.</summary>
        public string bakedFolder;

        /// <summary>Drops converted ids whose floor no longer exists (e.g. after removing the top floor).</summary>
        public void PruneConvertedFloors()
        {
            if (convertedFloors == null || data == null) return;
            convertedFloors.RemoveAll(id => data.FloorIndex(id) < 0);
        }

        /// <summary>True if the floor at this index has been converted (its generation is skipped).</summary>
        public bool IsConverted(int floorIndex)
        {
            if (convertedFloors == null || convertedFloors.Count == 0 || data == null) return false;
            if (floorIndex < 0 || floorIndex >= data.floors.Count) return false;
            var f = data.floors[floorIndex];
            return f != null && convertedFloors.Contains(f.id);
        }

        public event Action Changed;

        bool dirtyAll;
        readonly HashSet<int> dirtyFloors = new HashSet<int>();

        /// <summary>floorIndex -1 = all floors.</summary>
        public void MarkDirty(int floorIndex = -1)
        {
            if (floorIndex < 0) dirtyAll = true; else dirtyFloors.Add(floorIndex);
            Changed?.Invoke();
        }

        /// <summary>Returns true if everything is dirty; otherwise fills floors with pending indices. Clears pending state.</summary>
        public bool ConsumeDirty(List<int> floors)
        {
            bool all = dirtyAll;
            floors.Clear();
            floors.AddRange(dirtyFloors);
            dirtyAll = false;
            dirtyFloors.Clear();
            return all;
        }

        void OnValidate() => MarkDirty();

        /// <summary>The generated door of the opening with this id, or null. See <see cref="BuildingRenderer.FindDoor"/>.</summary>
        public Door FindDoor(string openingId)
        {
            var r = GetComponent<BuildingRenderer>();
            return r != null ? r.FindDoor(openingId) : null;
        }
    }
}
