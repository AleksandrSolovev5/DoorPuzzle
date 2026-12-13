using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

// Сначала строим путь по клеткам. Каждое перемещение станет отдельной дверью.
public static class PuzzleGenerator
{
    private static readonly Vector2Int[] Directions =
        { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    public static PuzzlePlan Generate(PuzzleConfig config)
    {
        var random = new Random(config.Seed);
        for (int attempt = 0; attempt < 500; attempt++)
        {
            var path = Walk(config, random);
            if (path == null || !HasEnoughChoices(path, config)) continue;

            // Выход делаем на внешней стене последней комнаты.
            Vector2Int last = path[path.Count - 1];
            var exits = new List<Vector2Int>();
            foreach (var direction in Directions)
                if (!path.Contains(last + direction)) exits.Add(direction);
            if (exits.Count == 0) continue;

            return new PuzzlePlan(path, exits[random.Next(exits.Count)], config.OneWayDoors, random);
        }
        throw new InvalidOperationException("Не удалось построить задачу. Измените seed: " + config.Seed);
    }

    private static List<Vector2Int> Walk(PuzzleConfig config, Random random)
    {
        var start = new Vector2Int(random.Next(3), random.Next(3));
        var path = new List<Vector2Int> { start };
        var visited = new HashSet<Vector2Int> { start };

        // Последнюю дверь оставляем для выхода. Для остальных нужны соседние клетки.
        while (path.Count < config.Doors)
        {
            var current = path[path.Count - 1];
            var options = new List<Vector2Int>();
            int movesLeft = config.Doors - path.Count;
            int missing = config.Rooms - visited.Count;
            foreach (var direction in Directions)
            {
                var next = current + direction;
                if (next.x < 0 || next.x >= 3 || next.y < 0 || next.y >= 3) continue;
                if (missing == 0 && !visited.Contains(next)) continue;
                if (missing == movesLeft && visited.Contains(next)) continue;
                if (Passages(path, current, next) >= 2) continue;
                options.Add(next);
            }
            if (options.Count == 0) return null;
            var chosen = options[random.Next(options.Count)];
            path.Add(chosen);
            visited.Add(chosen);
        }
        return path;
    }

    // В одной стене помещаются две двери. Считаем проходы в обе стороны.
    public static int Passages(List<Vector2Int> path, Vector2Int a, Vector2Int b)
    {
        int count = 0;
        for (int i = 1; i < path.Count; i++)
            if ((path[i - 1] == a && path[i] == b) || (path[i - 1] == b && path[i] == a))
                count++;
        return count;
    }

    private static bool HasEnoughChoices(List<Vector2Int> path, PuzzleConfig config)
    {
        var rooms = new HashSet<Vector2Int>(path);
        if (rooms.Count != config.Rooms || path[0] == path[path.Count - 1]) return false;
        int branches = 0;
        bool threeNeighbours = false;
        foreach (var room in rooms)
        {
            int doors = 0;
            int neighbours = 0;
            foreach (var direction in Directions)
            {
                int count = Passages(path, room, room + direction);
                doors += count;
                if (count > 0) neighbours++;
            }
            if (room == path[0] && doors < 3) return false;
            if (doors >= 3) branches++;
            if (neighbours >= 3) threeNeighbours = true;
        }
        if (config.OneWayDoors > 0 && !threeNeighbours) return false;
        return branches >= config.MinBranchingRooms;
    }
}
