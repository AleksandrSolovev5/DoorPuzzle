using System.Collections.Generic;

// Обход в ширину (BFS) определяет, до каких комнат ещё можно добраться.
public static class PuzzleDeadEnd
{
    public static bool IsDeadEnd(PuzzleBoard board, RoomView current)
    {
        if (board.ClosedCount == board.Doors.Length) return false;
        foreach (DoorView door in board.Doors) if (door.IsExit && door.IsClosed) return true;
        if (current == null) return true;
        var reached = new HashSet<RoomView> { current };
        var pending = new Queue<RoomView>();
        pending.Enqueue(current);
        while (pending.Count > 0)
        {
            RoomView room = pending.Dequeue();
            foreach (DoorView door in board.Doors)
            {
                if (door.IsClosed || door.IsExit || !door.CanTraverseFrom(room)) continue;
                RoomView next = door.OtherRoom(room);
                if (next != null && reached.Add(next)) pending.Enqueue(next);
            }
        }
        // У односторонней двери нужно попасть именно к разрешённому входу.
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
