using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Привязки кнопок хранятся в сцене. При открытии списка обновляем доступность задач и подписи.
public sealed class PuzzleSelectionView : MonoBehaviour
{
    [SerializeField] private List<Button> puzzleButtons = new List<Button>();
    [SerializeField] private List<Text> titles = new List<Text>();
    [SerializeField] private List<Text> statuses = new List<Text>();
    private PuzzleProgress progress;
    [SerializeField] private RectTransform composition;

    public void Initialize(PuzzleProgress savedProgress) { progress = savedProgress; Refresh(); }

    public void Refresh()
    {
        for (int i = 0; i < puzzleButtons.Count; i++)
        {
            bool unlocked = progress.IsUnlocked(i);
            bool completed = progress.IsCompleted(i);
            puzzleButtons[i].interactable = unlocked;
            puzzleButtons[i].GetComponent<Image>().color = unlocked
                ? PuzzleVisualStyle.Surface : PuzzleVisualStyle.Secondary;
            titles[i].color = unlocked ? PuzzleVisualStyle.Text : PuzzleVisualStyle.MutedText;
            statuses[i].text = completed ? "COMPLETED" : unlocked ? "OPEN" : "LOCKED";
            statuses[i].color = completed ? PuzzleVisualStyle.Success : PuzzleVisualStyle.MutedText;
        }
    }

    private void LateUpdate() => Fit();

    private void Fit()
    {
        if (composition == null) return;
        Rect available = ((RectTransform)transform).rect;
        composition.localScale = Vector3.one * Mathf.Max(0.01f,
            Mathf.Min(available.width / 1080f, available.height / 1920f));
    }

}
