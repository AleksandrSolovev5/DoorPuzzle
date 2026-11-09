using UnityEngine;

// All geometry is saved in this prefab, including separate parallel doors.
public sealed class PuzzleBoard : MonoBehaviour
{
#if UNITY_EDITOR
    [Header("Editor test route - not included in the player")]
    public RoomView TestStart;
    public DoorView[] TestRoute;
#endif
    public RoomView[] Rooms;
    public DoorView[] Doors;
    public Transform Player;
    public GameObject StartHints;
    public PuzzleAtmosphere Atmosphere;
    public Vector2 BoundsCenter;
    public Vector2 BoundsSize;
    public int ClosedCount
    {
        get { int count = 0; foreach (DoorView door in Doors) if (door.IsClosed) count++; return count; }
    }
    public PuzzlePalette Palette => PuzzlePalette.For(Atmosphere);
}
