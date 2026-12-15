using UnityEngine;

// Определяем, на какую дверь указывает свайп. Доступность проверяет контроллер.
public static class PuzzleSwipeResolver
{
    public static RoomView RoomAtPoint(PuzzleBoard puzzle, Vector2 point)
    {
        foreach (RoomView room in puzzle.Rooms) if (room.Contains(point)) return room;
        return null;
    }

    // Свайп должен начаться в текущей комнате. Если подходящей двери нет, возвращаем −1.
    public static int FindDoor(PuzzleBoard puzzle, RoomView currentRoom,
        Vector2 start, Vector2 end)
    {
        if (currentRoom == null || !currentRoom.Contains(start)) return -1;
        RoomView target = RoomAtPoint(puzzle, end);
        if (target == currentRoom) return -1;

        int best = -1;
        float bestDistance = float.PositiveInfinity;
        for (int i = 0; i < puzzle.Doors.Length; i++)
        {
            DoorView door = puzzle.Doors[i];
            if (!door.Touches(currentRoom)) continue;
            if (target != null)
            {
                if (door.IsExit || door.OtherRoom(currentRoom) != target) continue;
            }
            else if (!door.IsExit || !CrossesExit(currentRoom, door, start, end))
                continue;

            // Когда в стене два прохода, выбираем ближайший к линии свайпа.
            float distance = DistanceToSegment(door.Position, start, end);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = i;
        }
        return best;
    }

    private static bool CrossesExit(RoomView room, DoorView door,
        Vector2 start, Vector2 end)
    {
        // Свайп наружу должен пересечь стену рядом с выходом.
        Vector2 normal = door.Vertical
            ? new Vector2(Mathf.Sign(door.Position.x - room.Center.x), 0)
            : new Vector2(0, Mathf.Sign(door.Position.y - room.Center.y));
        // Знак расстояния до стены показывает сторону. Для выхода жест должен идти изнутри наружу.
        float before = Vector2.Dot(start - door.Position, normal);
        float after = Vector2.Dot(end - door.Position, normal);
        if (before >= 0f || after <= 0f) return false;
        // Находим точку, где расстояние до стены становится нулевым, и проверяем близость к проёму.
        Vector2 crossing = Vector2.Lerp(start, end, -before / (after - before));
        float offset = door.Vertical ? crossing.y - door.Position.y : crossing.x - door.Position.x;
        return Mathf.Abs(offset) <= DoorView.Width;
    }

    // Сравниваем квадраты расстояний. Clamp01 ограничивает проекцию точки отрезком свайпа.
    private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 edge = end - start;
        if (edge.sqrMagnitude < 0.000001f) return (point - start).sqrMagnitude;
        Vector2 nearest = start + edge * Mathf.Clamp01(Vector2.Dot(point - start, edge) / edge.sqrMagnitude);
        return (point - nearest).sqrMagnitude;
    }
}
