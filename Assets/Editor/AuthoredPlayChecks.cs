using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using Object = UnityEngine.Object;

// Runs only in the editor; all moves go through the actual game controller.
public static class AuthoredPlayChecks
{
    static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly Stack<IEnumerator> routines = new Stack<IEnumerator>();
    static DoorPuzzleGame game;
    static PuzzleCatalog catalog;
    static PuzzleProgress originalProgress;
    static float originalSpeed;
    static int originalSavedCount;
    static string checkName;
    static T Get<T>(string field) => (T)typeof(DoorPuzzleGame).GetField(field, Flags).GetValue(game);
    static void Set(string field, object value) => typeof(DoorPuzzleGame).GetField(field, Flags).SetValue(game, value);
    static object Call(string name, params object[] values) => typeof(DoorPuzzleGame).GetMethod(name, Flags).Invoke(game, values);
    static void Check(bool condition, string message) => AuthoredPuzzleTools.Require(condition, message);

    [MenuItem("Door Puzzle/Run Play checks _F9")]
    public static void Run() => Start(FullRun(), "PLAY");
    [MenuItem("Door Puzzle/Check layouts at current aspect _F10")]
    public static void Layouts() => Start(LayoutRun(), "LAYOUT");

    static void Start(IEnumerator routine, string name)
    {
        if (!EditorApplication.isPlaying || routines.Count > 0) throw new InvalidOperationException("Enter Play and wait for any previous checks.");
        game = Object.FindAnyObjectByType<DoorPuzzleGame>();
        catalog = AssetDatabase.LoadAssetAtPath<PuzzleCatalog>(AuthoredPuzzleTools.CatalogPath);
        if (Get<PuzzleCatalog>("catalog") != catalog)
            throw new InvalidOperationException("These regression checks use the original eight tasks. Use Door Puzzle/Check generated bank in Play for generated tasks, or restore the original campaign.");
        originalProgress = Get<PuzzleProgress>("progress");
        originalSavedCount = PlayerPrefs.GetInt(PuzzleProgress.SaveKey, 0);
        originalSpeed = Time.timeScale;
        Time.timeScale = 20;
        var testingProgress = new PuzzleProgress(catalog.Count, catalog.Count, n => { });
        Set("progress", testingProgress);
        Get<PuzzleUI>("ui").Initialize(testingProgress);
        checkName = name;
        routines.Push(routine);
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        try
        {
            Check(EditorApplication.isPlaying, "Play stopped during checks");
            if (routines.Peek().MoveNext())
            {
                if (routines.Peek().Current is IEnumerator nested) routines.Push(nested);
                return;
            }
            routines.Pop();
            if (routines.Count == 0) Finish(null);
        }
        catch (Exception error) { Finish(error); }
    }

    static void Finish(Exception error)
    {
        routines.Clear(); EditorApplication.update -= Tick;
        Time.timeScale = originalSpeed;
        if (game)
        {
            game.ReturnHome(); Set("progress", originalProgress);
            Get<PuzzleUI>("ui").Initialize(originalProgress);
        }
        string result = error == null ? "AUTHORED_" + checkName + "_OK " + Screen.width + "x" + Screen.height : "AUTHORED_" + checkName + "_FAILED: " + error;
        Directory.CreateDirectory(".utmp/AuthoredVerification");
        File.AppendAllText(".utmp/AuthoredVerification/PlayChecks.txt", DateTime.UtcNow.ToString("O") + " " + result + "\n");
        if (error == null) Debug.Log(result); else Debug.LogException(error);
    }

    static void Load(int index)
    {
        game.ReturnHome(); game.OpenPuzzleSelection(); game.SelectPuzzle(index);
        Check(Get<PuzzleGameState>("state") == PuzzleGameState.ChooseStartRoom, "Loading " + index);
        Check(Get<PuzzleBoard>("level").ClosedCount == 0, "Fresh board has a closed door");
    }

    static IEnumerator WaitForMove()
    {
        double until = EditorApplication.timeSinceStartup + 10;
        while (Get<bool>("busy"))
        {
            Check(EditorApplication.timeSinceStartup < until, "Move timeout");
            yield return null;
        }
    }

    static IEnumerator FullRun()
    {
        for (int index = 0; index < catalog.Count; index++)
        {
            Load(index);
            var board = Get<PuzzleBoard>("level");
            Call("TryChooseStartRoom", board.TestStart.Center);
            Check(Get<RoomView>("currentRoom") == board.TestStart && board.Player.gameObject.activeSelf, "Start selection");
            for (int i = 0; i < board.TestRoute.Length; i++)
            {
                var door = board.TestRoute[i];
                Check((bool)Call("TryMoveThroughDoor", door.Index), "Witness move rejected: " + index + "/" + i);
                Check(!(bool)Call("TryMoveThroughDoor", door.Index), "Second move accepted during animation");
                yield return WaitForMove();
                Check(door.IsClosed && board.ClosedCount == i + 1, "Door state/count after animation");
                Check(!(bool)Call("TryMoveThroughDoor", door.Index), "Closed door reused");
                if (i + 1 < board.TestRoute.Length) Check(Get<PuzzleGameState>("state") == PuzzleGameState.Playing, "Witness lost early");
            }
            PuzzleGameState expected = index == catalog.Count - 1 ? PuzzleGameState.GameComplete :
                catalog.Puzzles[index + 1].Level != catalog.Puzzles[index].Level ? PuzzleGameState.LevelComplete : PuzzleGameState.PuzzleComplete;
            Check(Get<PuzzleGameState>("state") == expected, "Completion state for puzzle " + index);
            if (expected == PuzzleGameState.PuzzleComplete) game.NextPuzzle();
            else if (expected == PuzzleGameState.LevelComplete) game.NextLevel();
            else game.StartGame();
            Check(Get<PuzzleGameState>("state") == PuzzleGameState.ChooseStartRoom, "Next/Play Again transition");
        }

        Load(0);
        var first = Get<PuzzleBoard>("level");
        var exit = first.Doors.Single(d => d.IsExit);
        Call("TryChooseStartRoom", exit.RoomA.Center);
        Call("TryMoveThroughDoor", exit.Index);
        yield return WaitForMove();
        Check(Get<PuzzleGameState>("state") == PuzzleGameState.Lose, "Early EXIT must lose");
        game.RestartPuzzle();
        Check(Get<PuzzleBoard>("level").ClosedCount == 0 && !Get<PuzzleBoard>("level").Player.gameObject.activeSelf, "Retry did not reset board");

        // A nonlocal dead end: current room still has EXIT, but another door is lost.
        Load(0); first = Get<PuzzleBoard>("level");
        Call("TryChooseStartRoom", first.Rooms[0].Center);
        foreach (int n in new[] { 0, 1 }) { Call("TryMoveThroughDoor", n); yield return WaitForMove(); }
        Check(Get<PuzzleGameState>("state") == PuzzleGameState.Lose, "Disconnected doors not detected");

        Load(4);
        var directed = Get<PuzzleBoard>("level");
        var arrow = directed.Doors.First(d => d.IsOneWay);
        RoomView reverse = arrow.OtherRoom(arrow.AllowedFromRoom);
        Call("TryChooseStartRoom", reverse.Center);
        Check(!(bool)Call("TryMoveThroughDoor", arrow.Index), "Reverse one-way passage accepted");
        Check(arrow.CanTraverseFrom(arrow.AllowedFromRoom), "Forward one-way passage rejected");

        Load(0); first = Get<PuzzleBoard>("level");
        Call("TryChooseStartRoom", first.TestStart.Center);
        var camera = Get<Camera>("mainCamera");
        var ui = Get<PuzzleUI>("ui");
        yield return null; yield return null;
        Canvas.ForceUpdateCanvases();
        var restart = game.GetComponentsInChildren<Button>().First(b => b.name == "RESTART");
        Vector2 buttonPoint = restart.transform.position;
        Check(ui.IsPointerOverUI(buttonPoint), "HUD button not blocking input at " + buttonPoint + " screen=" + Screen.width + "x" + Screen.height);
        Call("TryTap", buttonPoint);
        Check(!Get<bool>("busy") && first.ClosedCount == 0, "UI tap made a move");

        var swiped = first.TestRoute[0];
        var from = Get<RoomView>("currentRoom");
        Vector2 normal = swiped.Vertical ? new Vector2(Mathf.Sign(swiped.Position.x - from.Center.x), 0) : new Vector2(0, Mathf.Sign(swiped.Position.y - from.Center.y));
        Vector2 begin = camera.WorldToScreenPoint(swiped.Position - normal * 0.6f);
        Vector2 end = camera.WorldToScreenPoint(swiped.Position + normal * 0.6f);
        Call("BeginGesture", begin); Set("gestureMaxDistanceSquared", (end - begin).sqrMagnitude);
        Call("EndGesture", end);
        Check(Get<bool>("busy"), "Swipe did not start a move");
        yield return WaitForMove();
        Check(swiped.IsClosed, "Swipe closed the wrong parallel door");
        game.RestartPuzzle();
        Check(Get<PuzzleBoard>("level").Doors.All(d => !d.IsClosed), "Restart retained closed state");

        game.ReturnHome();
        foreach (Toggle toggle in game.GetComponentsInChildren<Toggle>(true))
        {
            toggle.isOn = false;
            var source = toggle.name.StartsWith("MUSIC") ? game.GetComponents<AudioSource>()[0] : Get<AudioSource>("soundEffects");
            Check(source.mute, "Audio off switch failed");
            toggle.isOn = true; Check(!source.mute, "Audio on switch failed");
        }
        int saved = 0;
        var progress = new PuzzleProgress(8, 0, n => saved = n);
        Check(!progress.IsUnlocked(1) && progress.Complete(0) && saved == 1, "Progress unlock/save");
        Check(!progress.Complete(0) && !progress.Complete(2), "Progress replay/skip");
        var reloaded = new PuzzleProgress(8, saved, n => saved = n);
        Check(reloaded.PlayIndex == 1 && reloaded.IsUnlocked(1), "Progress reload");
        Check(PlayerPrefs.GetInt(PuzzleProgress.SaveKey, 0) == originalSavedCount, "Tests changed real saved progress");
        Debug.Log("AUTHORED_BEHAVIOUR_OK: 8 winning routes, busy/reuse guards, next/level/game transitions, early EXIT, nonlocal dead end, direction, UI block, swipe, restart, audio controls, progress reload; real progress preserved.");
    }

    static IEnumerator LayoutRun()
    {
        for (int i = 0; i < catalog.Count; i++)
        {
            Load(i); yield return null; yield return null;
            var board = Get<PuzzleBoard>("level"); var camera = Get<Camera>("mainCamera");
            Rect available = Get<PuzzleUI>("ui").GameplayScreenArea(catalog.Puzzles[i].Level == 2);
            foreach (float x in new[] { -0.5f, 0.5f }) foreach (float y in new[] { -0.5f, 0.5f })
            {
                Vector2 corner = board.BoundsCenter + Vector2.Scale(board.BoundsSize, new Vector2(x, y));
                Vector2 screen = camera.WorldToScreenPoint(corner);
                Check(available.Contains(screen), "Board clipped: " + i + " at " + Screen.width + "x" + Screen.height);
            }
            foreach (var button in game.GetComponentsInChildren<Button>())
            {
                var corners = new Vector3[4]; ((RectTransform)button.transform).GetWorldCorners(corners);
                foreach (var corner in corners) Check(corner.x >= -1 && corner.y >= -1 && corner.x <= Screen.width + 1 && corner.y <= Screen.height + 1, "HUD clipped: " + button.name);
            }
        }
    }
}
