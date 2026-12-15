using System;

// Номер ступени в коде начинается с нуля. На каждом уровне четыре задачи.
public sealed class PuzzleConfig
{
    public readonly int Rooms;
    public readonly int Doors;
    public readonly int OneWayDoors;
    public readonly int MinBranchingRooms; // комнаты с 3+ дверями
    public readonly int Seed;

    // Индексы 0–3 соответствуют первому уровню, 4–7 второму.
    public PuzzleConfig(int stage, int campaignSeed)
    {
        if (stage < 0 || stage >= 8) throw new ArgumentOutOfRangeException(nameof(stage));
        // У каждой задачи свой seed. С тем же исходным числом можно повторить генерацию.
        Seed = unchecked(campaignSeed + stage * 100003);
        // При делении целых чисел дробная часть отбрасывается. На шагах 3 и 6 число комнат не растёт.
        Rooms = 3 + stage - stage / 3;  // 3, 4, 5, 5, 6, 7, 7, 8
        Doors = stage == 0 ? 4 : stage + 5;
        if (stage >= 4) Doors++;       // Выход тоже входит в число дверей.

        // На втором уровне сначала вводим одну одностороннюю дверь, затем две.
        if (stage >= 4) OneWayDoors = 1;
        if (stage >= 6) OneWayDoors = 2;

        // Каждое число задаёт минимум развилок для одной задачи. Выход при подсчёте не учитываем.
        int[] minimum = { 1, 2, 1, 3, 3, 4, 5, 5 };
        MinBranchingRooms = minimum[stage];
    }
}
