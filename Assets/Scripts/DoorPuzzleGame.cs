using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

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
    private GameObject levelRoot;
    private GameObject startRoomHints;
    private DoorView[] doorViews;
    private Transform player;
    private int currentLevelIndex;
    private int currentPuzzleIndex;
    private RoomView currentRoom;
    private PuzzleGameState state;
    private bool busy;
    private Rect lastCameraArea;
    private Vector2Int lastCameraScreenSize;
    private bool gestureActive;
    private bool gestureIsTouch;
    private int gestureTouchIndex;
    private int gestureTouchId;
    private Vector2 gestureStartScreen;
    private Vector2 gestureStartWorld;
    private float gestureMaxDistanceSquared;
    private RoomView gestureRoom;
    private PuzzleGameState gestureState;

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
        if (progress == null)
            progress = new PuzzleProgress(catalog.Count,
                PlayerPrefs.GetInt(catalog.SaveKey, 0), completed =>
                {
                    PlayerPrefs.SetInt(catalog.SaveKey, completed);
                    // Persist at victory, before NEXT or an application shutdown.
                    PlayerPrefs.Save();
                });
        ui.Initialize(progress);
        music.Initialize(menuMusic, level1Music, level2Music);
        if (doorCloseSound == null || puzzleCompleteSound == null)
            Debug.LogWarning("Sound effect references are missing on DoorPuzzleGame in the main scene.");
        ShowMainMenu();
    }

    private void Update()
    {
        if (!CanAcceptGameplayInput())
        {
            CancelGesture();
            return;
        }

        if (gestureActive)
        {
            UpdateGesture();
            return;
        }

        // Track one finger. Ignore secondary fingers and touch-emulated mouse
        // events so a single gesture can never produce two moves.
        if (Touchscreen.current != null)
        {
            bool touchInUse = false;
            for (int i = 0; i < Touchscreen.current.touches.Count; i++)
            {
                var touch = Touchscreen.current.touches[i];
                touchInUse |= touch.press.isPressed || touch.press.wasReleasedThisFrame;
                if (!touch.press.wasPressedThisFrame) continue;
                BeginGesture(touch.startPosition.ReadValue());
                gestureIsTouch = true;
                gestureTouchIndex = i;
                gestureTouchId = touch.touchId.ReadValue();
                if (gestureActive) UpdateGesture();
                return;
            }
            if (touchInUse) return;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            BeginGesture(Mouse.current.position.ReadValue());
            gestureIsTouch = false;
            if (gestureActive) UpdateGesture();
        }
    }

    private void BeginGesture(Vector2 screenPosition)
    {
        if (ui.IsPointerOverUI(screenPosition)) return;
        if (currentLevelIndex == 1 && !ui.GameplayScreenArea(true).Contains(screenPosition)) return;
        gestureActive = true;
        gestureStartScreen = screenPosition;
        gestureStartWorld = mainCamera.ScreenToWorldPoint(screenPosition);
        gestureMaxDistanceSquared = 0f;
        gestureState = state;
        gestureRoom = state == PuzzleGameState.Playing &&
            PuzzleSwipeResolver.ContainsRoom(level, currentRoom, gestureStartWorld) ? currentRoom : null;
    }

    private void UpdateGesture()
    {
        Vector2 position;
        bool released;
        if (gestureIsTouch)
        {
            Touchscreen screen = Touchscreen.current;
            if (screen == null || gestureTouchIndex >= screen.touches.Count)
            {
                CancelGesture();
                return;
            }
            var touch = screen.touches[gestureTouchIndex];
            if (touch.touchId.ReadValue() != gestureTouchId ||
                touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled)
            {
                CancelGesture();
                return;
            }
            position = touch.position.ReadValue();
            released = touch.press.wasReleasedThisFrame;
            if (!touch.press.isPressed && !released)
            {
                CancelGesture();
                return;
            }
        }
        else
        {
            if (Mouse.current == null)
            {
                CancelGesture();
                return;
            }
            position = Mouse.current.position.ReadValue();
            released = Mouse.current.leftButton.wasReleasedThisFrame;
            if (!Mouse.current.leftButton.isPressed && !released)
            {
                CancelGesture();
                return;
            }
        }

        gestureMaxDistanceSquared = Mathf.Max(gestureMaxDistanceSquared,
            (position - gestureStartScreen).sqrMagnitude);
        if (released) EndGesture(position);
    }

    private void EndGesture(Vector2 screenPosition)
    {
        // Clear first: state changes and movement also cancel any pending gesture.
        gestureActive = false;
        if (!CanAcceptGameplayInput() || state != gestureState || ui.IsPointerOverUI(screenPosition)) return;
        float threshold = Mathf.Max(1f, minSwipeDistance);
        if (gestureMaxDistanceSquared < threshold * threshold)
        {
            TryTap(gestureStartScreen);
            return;
        }
        if (state != PuzzleGameState.Playing || gestureRoom != currentRoom) return;
        Vector2 end = mainCamera.ScreenToWorldPoint(screenPosition);
        int door = PuzzleSwipeResolver.FindDoor(level, currentRoom,
            gestureStartWorld, end, CanUseDoor);
        if (door >= 0) TryMoveThroughDoor(door);
    }

    private void CancelGesture()
    {
        gestureActive = false;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) CancelGesture();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) CancelGesture();
    }

    private void OnDisable() => CancelGesture();

    private bool CanUseDoor(int index)
    {
        return state == PuzzleGameState.Playing && !busy && level != null &&
            index >= 0 && index < level.Doors.Length &&
            !level.Doors[index].IsClosed && level.Doors[index].CanTraverseFrom(currentRoom);
    }

    private bool TryMoveThroughDoor(int index)
    {
        if (!CanUseDoor(index)) return false;
        CancelGesture();
        StartCoroutine(CrossDoor(index));
        return true;
    }

    private void LateUpdate()
    {
        if (level == null) return;
        Rect area = ui.GameplayScreenArea(currentLevelIndex == 1);
        if (area != lastCameraArea || lastCameraScreenSize != new Vector2Int(Screen.width, Screen.height))
        {
            CancelGesture();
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

        // Nearest ownership includes blocked/closed arrows: a miss never picks
        // a neighbouring parallel door just because that one is usable.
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
        player.position = room.SpawnPoint.position;
        player.gameObject.SetActive(true);
        SetState(PuzzleGameState.Playing);
    }

    private IEnumerator CrossDoor(int index)
    {
        if (!CanUseDoor(index)) yield break;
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
        yield return doorViews[index].AnimateClosed(0.35f);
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
        Vector3 start = player.position;
        float beforeDoor = Vector3.Distance(start, crossing);
        float totalDistance = beforeDoor + Vector3.Distance(crossing, destination);
        float traveled = 0f;

        while (traveled < totalDistance)
        {
            traveled = Mathf.Min(traveled + PlayerMoveSpeed * Time.deltaTime, totalDistance);
            player.position = traveled < beforeDoor
                ? Vector3.MoveTowards(start, crossing, traveled)
                : Vector3.MoveTowards(crossing, destination, traveled - beforeDoor);
            yield return null;
        }
        player.position = destination;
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

        // PLAY AGAIN retains its existing behavior; PLAY resumes the frontier.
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
        CancelGesture();
        state = nextState;
        music.PlayForState(nextState, currentLevelIndex);
        ui.ShowState(nextState);
        if (startRoomHints != null)
            startRoomHints.SetActive(nextState == PuzzleGameState.ChooseStartRoom);
    }

    private void ClearPuzzle()
    {
        // Every replacement path cancels movement before destroying its views.
        StopAllCoroutines();
        CancelGesture();
        if (soundEffects != null) soundEffects.Stop();
        if (levelRoot != null)
        {
            levelRoot.SetActive(false);
            Destroy(levelRoot);
        }
        levelRoot = null;
        startRoomHints = null;
        level = null;
        doorViews = null;
        player = null;
        currentRoom = null;
        busy = false;
    }

    private void LoadPuzzle(int index)
    {
        if (index < 0 || index >= catalog.Count) return;
        ClearPuzzle();
        currentPuzzleIndex = index;
        currentLevelIndex = catalog.Puzzles[index].Level - 1;
        level = Instantiate(catalog.Puzzles[index].Prefab, transform);
        levelRoot = level.gameObject;
        doorViews = level.Doors;
        for (int i = 0; i < doorViews.Length; i++) doorViews[i].Index = i;
        startRoomHints = level.StartHints;
        player = level.Player;
        player.gameObject.SetActive(false);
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
