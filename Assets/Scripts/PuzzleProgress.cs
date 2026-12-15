using System;

// Число пройденных задач совпадает с индексом следующей. Например, после трёх задач открывается индекс 3.
public sealed class PuzzleProgress
{
    public const string SaveKey = "DoorPuzzle.CompletedPuzzleCount.v1";
    private readonly Action<int> save;
    public int TotalCount { get; }
    public int CompletedCount { get; private set; }
    // Если пройдена вся кампания, кнопка PLAY снова запускает первую задачу.
    public int PlayIndex => CompletedCount < TotalCount ? CompletedCount : 0;

    // Контроллер передаёт метод сохранения. Вызываем его при открытии следующей задачи или завершении игры.
    public PuzzleProgress(int totalCount, int savedCount, Action<int> persist)
    {
        if (totalCount <= 0) throw new ArgumentOutOfRangeException(nameof(totalCount));
        TotalCount = totalCount;
        CompletedCount = Math.Max(0, Math.Min(savedCount, totalCount));
        save = persist ?? throw new ArgumentNullException(nameof(persist));
    }

    public bool IsUnlocked(int index) => index >= 0 && index < TotalCount && index <= CompletedCount;
    public bool IsCompleted(int index) => index >= 0 && index < CompletedCount;

    public bool Complete(int index)
    {
        // Прогресс увеличивается только за первую ещё не пройденную задачу.
        if (!IsUnlocked(index) || index != CompletedCount) return false;
        int next = CompletedCount + 1;
        save(next);
        CompletedCount = next;
        return true;
    }
}
