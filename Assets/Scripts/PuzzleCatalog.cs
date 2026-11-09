using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Door Puzzle/Catalog")]
public sealed class PuzzleCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public string Title;
        [Min(1)] public int Level = 1;
        public PuzzleBoard Prefab;
    }
    public Entry[] Puzzles;
    [Tooltip("Leave empty for the original campaign. Generated campaigns use their own progress.")]
    public string SaveId;
    public string SaveKey => string.IsNullOrEmpty(SaveId) ? PuzzleProgress.SaveKey : "DoorPuzzle.Campaign." + SaveId;
    public int Count => Puzzles.Length;
    public int NumberInLevel(int index)
    {
        int number = 1;
        for (int i = index - 1; i >= 0 && Puzzles[i].Level == Puzzles[index].Level; i--) number++;
        return number;
    }
    public int CountInLevel(int index)
    {
        int count = 0;
        foreach (Entry entry in Puzzles) if (entry.Level == Puzzles[index].Level) count++;
        return count;
    }
}
