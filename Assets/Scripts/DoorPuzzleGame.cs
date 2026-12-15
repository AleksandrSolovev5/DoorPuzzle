using System.Collections;
using UnityEngine;

// Состояние определяет, какую панель видит игрок и какие действия ему доступны.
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

// Контроллер связывает выбранную задачу, ввод игрока, движение персонажа и смену экранов.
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
    // Здесь level хранит экземпляр одной задачи. Номер уровня хранится отдельно в currentLevelIndex.
    private PuzzleBoard level;
    private readonly PuzzleInput input = new PuzzleInput();
    private int currentLevelIndex;
    private int currentPuzzleIndex;
    private RoomView currentRoom;
    private PuzzleGameState state;
    private bool busy;
    private Rect lastCameraArea;
    private Vector2Int lastCameraScreenSize;

    // При запуске сцены загружаем прогресс выбранной кампании и готовим главное меню.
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

    // Сохраняем число пройденных задач. При повторном запуске все двери на поле снова открыты.
    private void SaveProgress(int completed)
    {
        PlayerPrefs.SetInt(catalog.SaveKey, completed);
        PlayerPrefs.Save();
    }

    // Unity вызывает Update каждый кадр. Обрабатываем жест один раз, когда игрок отпустил палец или кнопку.
    private void Update()
    {
        if (!CanAcceptGameplayInput()) return;
        if (!input.Read(ui, out Vector2 start, out Vector2 end, out float distance)) return;
        if (currentLevelIndex == 1 && !ui.GameplayScreenArea(true).Contains(start)) return;

        // Различаем нажатие и свайп по максимальному смещению от начальной точки.
        if (distance < minSwipeDistance)
            TryTap(start);
        else if (state == PuzzleGameState.Playing)
        {
            int door = PuzzleSwipeResolver.FindDoor(level, currentRoom,
                mainCamera.ScreenToWorldPoint(start), mainCamera.ScreenToWorldPoint(end));
            TryMoveThroughDoor(door);
        }
    }

    // Если игра ушла в фон, незаконченный жест при возвращении нужно сбросить.
    private void OnApplicationFocus(bool focused) { if (!focused) input.Cancel(); }
    private void OnApplicationPause(bool paused) { if (paused) input.Cancel(); }
    private void OnDisable() => input.Cancel();

    // Для хода нужна открытая дверь текущей комнаты, через которую можно пройти с этой стороны.
    private bool CanUseDoor(int index)
    {
        return state == PuzzleGameState.Playing && !busy && level != null &&
            index >= 0 && index < level.Doors.Length &&
            !level.Doors[index].IsClosed && level.Doors[index].CanTraverseFrom(currentRoom);
    }

    // Нажатие и свайп проходят одну и ту же проверку перед запуском движения.
    private bool TryMoveThroughDoor(int index)
    {
        if (!CanUseDoor(index)) return false;
        input.Cancel();
        StartCoroutine(CrossDoor(index));
        return true;
    }

    // После изменения размера окна или доступной области заново подгоняем камеру под поле.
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

        // Касание задано в пикселях экрана, а комнаты и двери расположены в координатах сцены.
        Vector3 world = mainCamera.ScreenToWorldPoint(screenPosition);
        if (state == PuzzleGameState.ChooseStartRoom)
        {
            TryChooseStartRoom(new Vector2(world.x, world.y));
            return;
        }

        // Выбираем ближайшую дверь до проверки доступности, чтобы не пройти через соседнюю по ошибке.
        DoorView nearest = null;
        float distance = float.PositiveInfinity;
        foreach (DoorView door in level.Doors)
        {
            float candidate = ((Vector2)world - door.Position).sqrMagnitude;
            if (candidate < distance) { nearest = door; distance = candidate; }
        }
        // Переводим размер области нажатия из пикселей в единицы сцены с учётом масштаба камеры.
        float pixelsPerUnit = Screen.height / (2f * mainCamera.orthographicSize);
        float density = Application.isMobilePlatform && Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 160f, 1, 4) : 1;
        float radius = Mathf.Max(0.36f, Mathf.Max(44f * ui.PixelScale, 22f * density) / pixelsPerUnit);
        if (nearest != null && (distance <= radius * radius || nearest.GetComponent<Collider2D>().OverlapPoint(world)))
            TryMoveThroughDoor(nearest.Index);
    }

    // Старт выбирает сам игрок. После выбора комнаты касания управляют переходами.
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
            // За выходом нет комнаты, поэтому продолжаем движение за стену в направлении двери.
            Vector2 outward = (door.Position - currentRoom.Center).normalized;
            destination = crossing + new Vector3(outward.x, outward.y, 0) * 0.6f;
        }
        else
        {
            Vector2 center = nextRoom.SpawnPoint.position;
            destination = new Vector3(center.x, center.y, 0);
        }

        // Корутина ждёт окончания движения и только потом запускает закрытие двери.
        yield return MovePlayerThroughDoor(crossing, destination);

        currentRoom = nextRoom;
        PlaySoundEffect(doorCloseSound);
        yield return door.AnimateClosed(0.35f);
        RefreshProgress();
        busy = false;

        // Победа возможна только при выходе последним ходом. В остальных случаях проверяем тупик.
        if (door.IsExit && level.ClosedCount == level.Doors.Length)
        {
            CompletePuzzle();
        }
        else if (PuzzleDeadEnd.IsDeadEnd(level, currentRoom))
        {
            SetState(PuzzleGameState.Lose);
        }
    }

    // По следующей записи каталога определяем, закончилась одна задача, уровень или вся игра.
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

    // Ведём персонажа через центр проёма, чтобы он не срезал путь сквозь стену.
    private IEnumerator MovePlayerThroughDoor(Vector3 crossing, Vector3 destination)
    {
        Vector3 start = level.Player.position;
        float beforeDoor = Vector3.Distance(start, crossing);
        float totalDistance = beforeDoor + Vector3.Distance(crossing, destination);
        float traveled = 0f;

        while (traveled < totalDistance)
        {
            // Скорость задана в единицах в секунду. deltaTime даёт время с предыдущего кадра.
            traveled = Mathf.Min(traveled + PlayerMoveSpeed * Time.deltaTime, totalDistance);
            level.Player.position = traveled < beforeDoor
                ? Vector3.MoveTowards(start, crossing, traveled)
                : Vector3.MoveTowards(crossing, destination, traveled - beforeDoor);
            yield return null;
        }
        level.Player.position = destination;
    }

    // Загружаем свежую копию того же поля, чтобы вернуть все двери в исходное состояние.
    public void RestartPuzzle()
    {
        if (state != PuzzleGameState.ChooseStartRoom &&
            state != PuzzleGameState.Playing && state != PuzzleGameState.Lose)
            return;

        LoadPuzzle(currentPuzzleIndex);
    }

    // Обе кнопки запуска вызывают этот метод через событие On Click в сцене Main.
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

    // При смене состояния сбрасываем жест и обновляем музыку, панели и подсказки старта.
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
        // Закрытие дверей меняет только созданную копию. Сам префаб остаётся в исходном состоянии.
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

    // Подбираем масштаб по более тесной стороне доступной области и оставляем запас в 5 %.
    private void FitPuzzleCamera(Rect area)
    {
        if (Screen.width <= 0 || Screen.height <= 0) return;
        float pixels = Mathf.Min(area.width / level.BoundsSize.x, area.height / level.BoundsSize.y) * 0.95f;
        mainCamera.orthographicSize = Screen.height / (2f * pixels);
        // Центр свободной области может быть смещён из-за верхней панели и нижних кнопок.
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
