using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

// Сначала строим путь по клеткам. Каждое перемещение станет отдельной дверью.
public static class PuzzleGenerator
{
    private static readonly Vector2Int[] Directions =
        { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    // Строим один выигрышный маршрут. Ограничиваем поиск 500 попытками на случай неподходящих параметров.
    public static PuzzlePlan Generate(PuzzleConfig config)
    {
        // Создаём генератор один раз, чтобы при повторной попытке получить другие шаги.
        var random = new Random(config.Seed);
        for (int attempt = 0; attempt < 500; attempt++)
        {
            var path = Walk(config, random);
            if (path == null || !HasEnoughChoices(path, config)) continue;

            // Для выхода годится стена, за которой нет другой комнаты.
            Vector2Int last = path[path.Count - 1];
            var exits = new List<Vector2Int>();
            foreach (var direction in Directions)
                if (!path.Contains(last + direction)) exits.Add(direction);
            if (exits.Count == 0) continue;

            return new PuzzlePlan(path, exits[random.Next(exits.Count)], config.OneWayDoors, random);
        }
        throw new InvalidOperationException("Не удалось построить задачу. Измените seed: " + config.Seed);
    }

    // Случайное блуждание по сетке 3 × 3. На каждом шаге выбираем допустимого соседа.
    private static List<Vector2Int> Walk(PuzzleConfig config, Random random)
    {
        var start = new Vector2Int(random.Next(3), random.Next(3));
        // В path сохраняем все шаги, а в visited каждую комнату учитываем один раз.
        var path = new List<Vector2Int> { start };
        var visited = new HashSet<Vector2Int> { start };

        // Четыре двери — это три перехода и выход. Вместе со стартом получаем четыре записи в path.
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
                // Когда все комнаты уже есть, разрешаем только возвраты.
                if (missing == 0 && !visited.Contains(next)) continue;
                // Если шагов осталось ровно по числу недостающих комнат, каждый шаг должен вести в новую.
                if (missing == movesLeft && visited.Contains(next)) continue;
                if (Passages(path, current, next) >= 2) continue;
                options.Add(next);
            }
            // Из тупика продолжить маршрут нельзя. Generate начнёт новую попытку.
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

    // Отбрасываем пути с совпадающими началом и концом или слишком малым числом развилок.
    private static bool HasEnoughChoices(List<Vector2Int> path, PuzzleConfig config)
    {
        var rooms = new HashSet<Vector2Int>(path);
        if (rooms.Count != config.Rooms || path[0] == path[path.Count - 1]) return false;
        int branches = 0;
        bool threeNeighbours = false;
        foreach (var room in rooms)
        {
            // Две двери в одной стене дают два прохода, но только одну соседнюю комнату.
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
        // Для задач со стрелками нужна хотя бы одна комната с тремя разными соседями.
        if (config.OneWayDoors > 0 && !threeNeighbours) return false;
        return branches >= config.MinBranchingRooms;
    }
}
