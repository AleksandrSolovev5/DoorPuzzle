using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

// Координаты комнат и дверей для сборки префаба.
public sealed class PuzzlePlan
{
    public const float RoomSize = 1.8f;
    public readonly Vector2[] Rooms;
    public readonly Door[] Doors;

    public sealed class Door
    {
        public int RoomA, RoomB;
        public Vector2 Position;
        public bool Vertical;
        public DoorDirection Direction;
        public bool IsExit => RoomB == -1;
        public bool Touches(int room) => RoomA == room || RoomB == room;
    }

    public PuzzlePlan(List<Vector2Int> path, Vector2Int exit, int arrows, Random random)
    {
        var cells = new List<Vector2Int>();
        foreach (var cell in path)
            if (!cells.Contains(cell)) cells.Add(cell);

        Rooms = new Vector2[cells.Count];
        for (int i = 0; i < cells.Count; i++)
            Rooms[i] = (Vector2)(cells[i] - Vector2Int.one) * RoomSize;

        Doors = new Door[path.Count];
        var candidates = new List<int>();
        for (int i = 0; i < path.Count; i++)
        {
            bool last = i == path.Count - 1;
            var a = path[i];
            var b = last ? a + exit : path[i + 1];
            int from = cells.IndexOf(a);
            var door = new Door
            {
                RoomA = from,
                RoomB = last ? -1 : cells.IndexOf(b),
                Position = Rooms[from] + (Vector2)(b - a) * (RoomSize / 2),
                Vertical = a.x != b.x
            };
            Doors[i] = door;
            if (last) break;
            candidates.Add(i);

            // Два прохода между теми же комнатами разносим по общей стене.
            if (PuzzleGenerator.Passages(path, a, b) == 2)
            {
                bool first = true;
                for (int j = 0; j < i; j++)
                    if (Doors[j].Touches(from) && Doors[j].Touches(door.RoomB)) first = false;
                Vector2 along = door.Vertical ? Vector2.up : Vector2.right;
                door.Position += along * (first ? -.42f : .42f);
            }
        }

        // Направление совпадает с маршрутом, поэтому стрелка не ломает решение.
        for (int i = 0; i < arrows; i++)
        {
            int pick = random.Next(candidates.Count);
            Doors[candidates[pick]].Direction = DoorDirection.AToB;
            candidates.RemoveAt(pick);
        }
    }
}
