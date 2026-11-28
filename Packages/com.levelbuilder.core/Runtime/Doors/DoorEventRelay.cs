using UnityEngine;
using UnityEngine.Events;

namespace LevelBuilder
{
    /// <summary>
    /// Forwards the <see cref="Door"/> on this object to its opening's <see cref="DoorSettings.onOpened"/> /
    /// <see cref="DoorSettings.onClosed"/>, looking the opening up by id in <see cref="building"/>.data when invoked
    /// (the data may have been replaced, e.g. by Undo). Serialized, so it also works on saved (converted, baked) doors.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Door))]
    public class DoorEventRelay : MonoBehaviour
    {
        public Building building;
        public string floorId;
        public string openingId;

        Door door;
        UnityAction opened, closed;

        void OnEnable()
        {
            door = GetComponent<Door>();
            if (door == null) return;
            opened ??= () => Forward(true);
            closed ??= () => Forward(false);
            door.onOpened.RemoveListener(opened);
            door.onClosed.RemoveListener(closed);
            door.onOpened.AddListener(opened);
            door.onClosed.AddListener(closed);
        }

        void OnDisable()
        {
            if (door == null) return;
            door.onOpened.RemoveListener(opened);
            door.onClosed.RemoveListener(closed);
        }

        void Forward(bool isOpened)
        {
            if (building == null || building.data == null) return;
            var f = building.data.floors.Find(x => x != null && x.id == floorId);
            if (f == null) return;
            var (_, o) = building.data.FindOpening(f, openingId);
            if (o == null || o.door == null) return;
            (isOpened ? o.door.onOpened : o.door.onClosed)?.Invoke();
        }
    }
}
