using System.Collections;
using UnityEngine;

public enum PuzzleGameState
{
    MainMenu,
    ChooseStartRoom,
    Playing,
    PuzzleComplete,
    Lose,
    LevelComplete,
    GameComplete,
    PuzzleSelection
}

public sealed class DoorPuzzleGame : MonoBehaviour
{
    [Header("Background music")]
    [SerializeField] private AudioClip menuMusic;
    [SerializeField] private AudioClip level1Music;
    [SerializeField] private AudioClip level2Music;

    [Header("Sound effects")]
    [SerializeField] private AudioClip doorCloseSound;
    [SerializeField] private AudioClip puzzleCompleteSound;
    [SerializeField, Range(0f, 1f)] private float soundEffectsVolume = 0.8f;

    [Header("Input")]
    [SerializeField, Min(1f)] private float minSwipeDistance = 60f;

    private const float PlayerMoveSpeed = 4.5f;

    [SerializeField] private PuzzleCatalog catalog;

    [SerializeField] private Camera mainCamera;
    [SerializeField] private PuzzleUI ui;
    [SerializeField] private PuzzleMusic music;
    [SerializeField] private AudioSource soundEffects;
    private bool soundEnabled = true;
    private PuzzleProgress progress;
    private PuzzleBoard level;
    private readonly PuzzleInput input = new PuzzleInput();
    private int currentLevelIndex;
    private int currentPuzzleIndex;
    private RoomView currentRoom;
    private PuzzleGameState state;
    private bool busy;
    private Rect lastCameraArea;
    private Vector2Int lastCameraScreenSize;

    private void Awake()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Screen.orientation = ScreenOrientation.Portrait;
        Application.targetFrameRate = 60;
#endif

        if (mainCamera == null)
        {
            Debug.LogError("Main scene needs a camera tagged MainCamera.");
            enabled = false;
            return;
        }

        mainCamera.backgroundColor = PuzzleVisualStyle.Background;
        progress = new PuzzleProgress(catalog.Count, PlayerPrefs.GetInt(catalog.SaveKey, 0), SaveProgress);
        ui.Initialize(progress);
        music.Initialize(menuMusic, level1Music, level2Music);
        if (doorCloseSound == null || puzzleCompleteSound == null)
            Debug.LogWarning("Sound effect references are missing on DoorPuzzleGame in the main scene.");
        ShowMainMenu();
    }

    private void SaveProgress(int completed)
    {
        PlayerPrefs.SetInt(catalog.SaveKey, completed);
        PlayerPrefs.Save();
    }

    private void Update()
    {
        if (!CanAcceptGameplayInput()) return;
        if (!input.Read(ui, out Vector2 start, out Vector2 end, out float distance)) return;
        if (currentLevelIndex == 1 && !ui.GameplayScreenArea(true).Contains(start)) return;

        // Короткое нажатие выбирает комнату или дверь. Свайп задаёт направление.
        if (distance < minSwipeDistance)
            TryTap(start);
        else if (state == PuzzleGameState.Playing)
        {
            int door = PuzzleSwipeResolver.FindDoor(level, currentRoom,
                mainCamera.ScreenToWorldPoint(start), mainCamera.ScreenToWorldPoint(end));
            TryMoveThroughDoor(door);
        }
    }

    private void OnApplicationFocus(bool focused) { if (!focused) input.Cancel(); }
    private void OnApplicationPause(bool paused) { if (paused) input.Cancel(); }
    private void OnDisable() => input.Cancel();

    private bool CanUseDoor(int index)
    {
        return state == PuzzleGameState.Playing && !busy && level != null &&
            index >= 0 && index < level.Doors.Length &&
            !level.Doors[index].IsClosed && level.Doors[index].CanTraverseFrom(currentRoom);
    }

    private bool TryMoveThroughDoor(int index)
    {
        if (!CanUseDoor(index)) return false;
        input.Cancel();
        StartCoroutine(CrossDoor(index));
        return true;
    }

    private void LateUpdate()
    {
        if (level == null) return;
        Rect area = ui.GameplayScreenArea(currentLevelIndex == 1);
        if (area != lastCameraArea || lastCameraScreenSize != new Vector2Int(Screen.width, Screen.height))
        {
            input.Cancel();
            FitPuzzleCamera(area);
        }
    }

    private void TryTap(Vector2 screenPosition)
    {
        if (!CanAcceptGameplayInput() || ui.IsPointerOverUI(screenPosition)) return;
        if (currentLevelIndex == 1 && !ui.GameplayScreenArea(true).Contains(screenPosition)) return;

        Vector3 world = mainCamera.ScreenToWorldPoint(screenPosition);
        if (state == PuzzleGameState.ChooseStartRoom)
        {
            TryChooseStartRoom(new Vector2(world.x, world.y));
            return;
        }

        // Сначала выбираем ближайшую дверь, затем проверяем доступность.
        DoorView nearest = null;
        float distance = float.PositiveInfinity;
        foreach (DoorView door in level.Doors)
        {
            float candidate = ((Vector2)world - door.Position).sqrMagnitude;
            if (candidate < distance) { nearest = door; distance = candidate; }
        }
        float pixelsPerUnit = Screen.height / (2f * mainCamera.orthographicSize);
        float density = Application.isMobilePlatform && Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 160f, 1, 4) : 1;
        float radius = Mathf.Max(0.36f, Mathf.Max(44f * ui.PixelScale, 22f * density) / pixelsPerUnit);
        if (nearest != null && (distance <= radius * radius || nearest.GetComponent<Collider2D>().OverlapPoint(world)))
            TryMoveThroughDoor(nearest.Index);
    }

    private void TryChooseStartRoom(Vector2 point)
    {
        if (state != PuzzleGameState.ChooseStartRoom || busy) return;
        RoomView room = PuzzleSwipeResolver.RoomAtPoint(level, point);
        if (room == null) return;
        currentRoom = room;
        level.Player.position = room.SpawnPoint.position;
        level.Player.gameObject.SetActive(true);
        SetState(PuzzleGameState.Playing);
    }

    // Пока персонаж движется и дверь закрывается, второй ход запрещён.
    private IEnumerator CrossDoor(int index)
    {
        DoorView door = level.Doors[index];
        busy = true;
        Vector3 crossing = new Vector3(door.Position.x, door.Position.y, 0);
        RoomView nextRoom = door.OtherRoom(currentRoom);
        Vector3 destination;
        if (door.IsExit)
        {
            Vector2 outward = (door.Position - currentRoom.Center).normalized;
            destination = crossing + new Vector3(outward.x, outward.y, 0) * 0.6f;
        }
        else
        {
            Vector2 center = nextRoom.SpawnPoint.position;
            destination = new Vector3(center.x, center.y, 0);
        }

        yield return MovePlayerThroughDoor(crossing, destination);

        currentRoom = nextRoom;
        PlaySoundEffect(doorCloseSound);
        yield return door.AnimateClosed(0.35f);
        RefreshProgress();
        busy = false;

        if (door.IsExit && level.ClosedCount == level.Doors.Length)
        {
            CompletePuzzle();
        }
        else if (PuzzleDeadEnd.IsDeadEnd(level, currentRoom))
        {
            SetState(PuzzleGameState.Lose);
        }
    }

    private void CompletePuzzle()
    {
        progress.Complete(currentPuzzleIndex);
        PlaySoundEffect(puzzleCompleteSound);
        if (currentPuzzleIndex + 1 == catalog.Count) SetState(PuzzleGameState.GameComplete);
        else if (catalog.Puzzles[currentPuzzleIndex + 1].Level != catalog.Puzzles[currentPuzzleIndex].Level)
            SetState(PuzzleGameState.LevelComplete);
        else SetState(PuzzleGameState.PuzzleComplete);
    }

    private void PlaySoundEffect(AudioClip clip)
    {
        if (soundEnabled && clip != null) soundEffects.PlayOneShot(clip, soundEffectsVolume);
    }

    public void SetMusicEnabled(bool enabled)
    {
        music.SetMusicEnabled(enabled);
    }

    public void SetSoundEnabled(bool enabled)
    {
        soundEnabled = enabled;
        soundEffects.mute = !enabled;
        if (!enabled) soundEffects.Stop();
    }

    private IEnumerator MovePlayerThroughDoor(Vector3 crossing, Vector3 destination)
    {
        Vector3 start = level.Player.position;
        float beforeDoor = Vector3.Distance(start, crossing);
        float totalDistance = beforeDoor + Vector3.Distance(crossing, destination);
        float traveled = 0f;

        while (traveled < totalDistance)
        {
            traveled = Mathf.Min(traveled + PlayerMoveSpeed * Time.deltaTime, totalDistance);
            level.Player.position = traveled < beforeDoor
                ? Vector3.MoveTowards(start, crossing, traveled)
                : Vector3.MoveTowards(crossing, destination, traveled - beforeDoor);
            yield return null;
        }
        level.Player.position = destination;
    }

    public void RestartPuzzle()
    {
        if (state != PuzzleGameState.ChooseStartRoom &&
            state != PuzzleGameState.Playing && state != PuzzleGameState.Lose)
            return;

        LoadPuzzle(currentPuzzleIndex);
    }

    public void StartGame()
    {
        if (state != PuzzleGameState.MainMenu && state != PuzzleGameState.GameComplete)
            return;

        // PLAY продолжает кампанию, PLAY AGAIN открывает первую задачу.
        int index = state == PuzzleGameState.GameComplete ? 0 : progress.PlayIndex;
        LoadPuzzle(index);
    }

    public void OpenPuzzleSelection()
    {
        if (state == PuzzleGameState.MainMenu) SetState(PuzzleGameState.PuzzleSelection);
    }

    public void SelectPuzzle(int index)
    {
        if (state != PuzzleGameState.PuzzleSelection || !progress.IsUnlocked(index)) return;
        LoadPuzzle(index);
    }

    public void NextPuzzle()
    {
        if (state != PuzzleGameState.PuzzleComplete) return;
        LoadPuzzle(currentPuzzleIndex + 1);
    }

    public void NextLevel()
    {
        if (state != PuzzleGameState.LevelComplete) return;
        LoadPuzzle(currentPuzzleIndex + 1);
    }

    public void ReturnHome()
    {
        ShowMainMenu();
    }

    private void ShowMainMenu()
    {
        ClearPuzzle();
        currentLevelIndex = 0;
        currentPuzzleIndex = 0;
        SetState(PuzzleGameState.MainMenu);
    }

    private bool CanAcceptGameplayInput()
    {
        return !busy && (state == PuzzleGameState.ChooseStartRoom ||
            state == PuzzleGameState.Playing);
    }

    private void SetState(PuzzleGameState nextState)
    {
        input.Cancel();
        state = nextState;
        music.PlayForState(nextState, currentLevelIndex);
        ui.ShowState(nextState);
        if (level != null)
            level.StartHints.SetActive(nextState == PuzzleGameState.ChooseStartRoom);
    }

    private void ClearPuzzle()
    {
        // Останавливаем движение до удаления поля.
        StopAllCoroutines();
        input.Cancel();
        if (soundEffects != null) soundEffects.Stop();
        if (level != null)
        {
            level.gameObject.SetActive(false);
            Destroy(level.gameObject);
            level = null;
        }
        currentRoom = null;
        busy = false;
    }

    // В игре загружаем готовый префаб из каталога, генерация уже завершена.
    private void LoadPuzzle(int index)
    {
        if (index < 0 || index >= catalog.Count) return;
        ClearPuzzle();
        currentPuzzleIndex = index;
        currentLevelIndex = catalog.Puzzles[index].Level - 1;
        level = Instantiate(catalog.Puzzles[index].Prefab, transform);
        for (int i = 0; i < level.Doors.Length; i++) level.Doors[i].Index = i;
        level.Player.gameObject.SetActive(false);
        mainCamera.orthographic = true;
        mainCamera.backgroundColor = level.Palette.Background;
        ui.SetGameplayPalette(level.Palette);
        FitPuzzleCamera(ui.GameplayScreenArea(currentLevelIndex == 1));
        RefreshProgress();
        SetState(PuzzleGameState.ChooseStartRoom);
    }

    private void FitPuzzleCamera(Rect area)
    {
        if (Screen.width <= 0 || Screen.height <= 0) return;
        float pixels = Mathf.Min(area.width / level.BoundsSize.x, area.height / level.BoundsSize.y) * 0.95f;
        mainCamera.orthographicSize = Screen.height / (2f * pixels);
        Vector2 center = level.BoundsCenter - (area.center - new Vector2(Screen.width, Screen.height) * 0.5f) / pixels;
        mainCamera.transform.position = new Vector3(center.x, center.y, -10);
        lastCameraArea = area;
        lastCameraScreenSize = new Vector2Int(Screen.width, Screen.height);
    }

    private void RefreshProgress()
    {
        ui.SetProgress(catalog.Puzzles[currentPuzzleIndex].Level, catalog.NumberInLevel(currentPuzzleIndex),
            catalog.CountInLevel(currentPuzzleIndex), level.ClosedCount, level.Doors.Length);
    }
}
