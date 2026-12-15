using UnityEngine;

// Компонент одной задачи. Хранит ссылки на комнаты, двери и персонажа в префабе.
public sealed class PuzzleBoard : MonoBehaviour
{
#if UNITY_EDITOR
    // Контрольный маршрут нужен для проверки в редакторе и не попадает в сборку игры.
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
    // Считаем закрытые двери прямо на поле, включая выход.
    public int ClosedCount
    {
        get { int count = 0; foreach (DoorView door in Doors) if (door.IsClosed) count++; return count; }
    }
    public PuzzlePalette Palette => PuzzlePalette.For(Atmosphere);
}
