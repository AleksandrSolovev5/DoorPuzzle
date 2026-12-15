using UnityEngine;

public sealed class PuzzleMusic : MonoBehaviour
{
    [SerializeField] private AudioSource source;
    private AudioClip menu;
    private AudioClip level1;
    private AudioClip level2;

    public void Initialize(AudioClip menuClip, AudioClip level1Clip, AudioClip level2Clip)
    {
        menu = menuClip;
        level1 = level1Clip;
        level2 = level2Clip;
        if (menu == null || level1 == null || level2 == null)
            Debug.LogError("Background music references are missing on DoorPuzzleGame in the main scene.");
    }

    // Для меню и каждого из двух уровней предусмотрены отдельные музыкальные дорожки.
    public void PlayForState(PuzzleGameState state, int levelIndex)
    {
        AudioClip clip = state == PuzzleGameState.MainMenu || state == PuzzleGameState.PuzzleSelection
            ? menu : levelIndex == 0 ? level1 : level2;
        // При повторе задачи или показе результата продолжаем тот же трек с текущего места.
        if (source.clip == clip) return;
        source.Stop();
        source.clip = clip;
        if (clip != null) source.Play();
    }

    public void SetMusicEnabled(bool enabled)
    {
        // Приглушаем источник, чтобы при включении музыки сохранить позицию воспроизведения.
        source.mute = !enabled;
    }

}
