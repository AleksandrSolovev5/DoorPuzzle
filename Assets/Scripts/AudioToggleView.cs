using UnityEngine;
using UnityEngine.UI;

// При переключении звука обновляем цвет, положение ползунка и надпись ON или OFF.
public sealed class AudioToggleView : MonoBehaviour
{
    public Image Track;
    public RectTransform Knob;
    public Text Status;
    public void Refresh(bool enabled)
    {
        Track.color = enabled ? PuzzleVisualStyle.Primary : PuzzleVisualStyle.Border;
        Knob.anchoredPosition = new Vector2(enabled ? 38 : -38, 0);
        Status.text = enabled ? "ON" : "OFF";
        Status.color = enabled ? PuzzleVisualStyle.Primary : PuzzleVisualStyle.MutedText;
    }
}
