using System.Collections.Generic;

// Обход в ширину (BFS) определяет, до каких комнат ещё можно добраться.
public static class PuzzleDeadEnd
{
    // Даже если все двери достижимы сейчас, порядок будущих ходов всё ещё важен.
    public static bool IsDeadEnd(PuzzleBoard board, RoomView current)
    {
        if (board.ClosedCount == board.Doors.Length) return false;
        // Если игрок уже вышел, а двери ещё остались, вернуться в дом нельзя.
        foreach (DoorView door in board.Doors) if (door.IsExit && door.IsClosed) return true;
        if (current == null) return true;
        // reached хранит найденные комнаты, pending — очередь тех, чьи проходы ещё нужно проверить.
        var reached = new HashSet<RoomView> { current };
        var pending = new Queue<RoomView>();
        pending.Enqueue(current);
        while (pending.Count > 0)
        {
            RoomView room = pending.Dequeue();
            foreach (DoorView door in board.Doors)
            {
                // Из дома наружу при обходе не выходим. Закрытые двери и проходы против стрелки пропускаем.
                if (door.IsClosed || door.IsExit || !door.CanTraverseFrom(room)) continue;
                RoomView next = door.OtherRoom(room);
                // Add вернёт true только при первом посещении. Так обход закончится даже при наличии циклов.
                if (next != null && reached.Add(next)) pending.Enqueue(next);
            }
        }
        // Для обычной двери достаточно добраться до любой стороны, для односторонней — до разрешённого входа.
        foreach (DoorView door in board.Doors)
        {
            if (door.IsClosed) continue;
            if (door.IsOneWay)
            {
                if (!reached.Contains(door.AllowedFromRoom)) return true;
            }
            else if (!reached.Contains(door.RoomA) && (door.RoomB == null || !reached.Contains(door.RoomB))) return true;
        }
        return false;
    }
}
