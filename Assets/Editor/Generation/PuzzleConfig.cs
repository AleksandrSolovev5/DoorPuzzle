using System;

// Номер ступени в коде начинается с нуля. На каждом уровне четыре задачи.
public sealed class PuzzleConfig
{
    public readonly int Rooms;
    public readonly int Doors;
    public readonly int OneWayDoors;
    public readonly int MinBranchingRooms;
    public readonly int Seed;

    public PuzzleConfig(int stage, int campaignSeed)
    {
        if (stage < 0 || stage >= 8) throw new ArgumentOutOfRangeException(nameof(stage));
        Seed = unchecked(campaignSeed + stage * 100003);
        Rooms = 3 + stage - stage / 3;  // 3, 4, 5, 5, 6, 7, 7, 8
        Doors = stage == 0 ? 4 : stage + 5;
        if (stage >= 4) Doors++;       // Выход тоже входит в число дверей.

        if (stage >= 4) OneWayDoors = 1;
        if (stage >= 6) OneWayDoors = 2;

        // Сколько комнат должны иметь хотя бы три внутренние двери.
        int[] minimum = { 1, 2, 1, 3, 3, 4, 5, 5 };
        MinBranchingRooms = minimum[stage];
    }
}
