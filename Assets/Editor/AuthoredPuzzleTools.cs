using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

// Small maintenance commands. No scene, UI or puzzle generation.
public static class AuthoredPuzzleTools
{
    public const string CatalogPath = "Assets/Prefabs/Authored/PuzzleCatalog.asset";
    static void Set(Object target, string name, Object value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(name).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Door Puzzle/Connect saved scene _F7")]
    public static void ConnectScene()
    {
        if (EditorApplication.isPlaying) return;
        var game = Object.FindAnyObjectByType<DoorPuzzleGame>();
        var ui = game.GetComponent<PuzzleUI>();
        var music = game.GetComponent<PuzzleMusic>() ?? game.gameObject.AddComponent<PuzzleMusic>();
        var sources = game.GetComponents<AudioSource>().ToList();
        while (sources.Count < 2) sources.Add(game.gameObject.AddComponent<AudioSource>());
        foreach (var source in sources) { source.playOnAwake = false; source.spatialBlend = 0; }
        sources[0].loop = true; sources[0].volume = 0.45f;
        Set(music, "source", sources[0]);
        Set(game, "mainCamera", Camera.main); Set(game, "ui", ui); Set(game, "music", music);
        Set(game, "soundEffects", sources[1]);
        if (!new SerializedObject(game).FindProperty("catalog").objectReferenceValue)
            Set(game, "catalog", AssetDatabase.LoadAssetAtPath<PuzzleCatalog>(CatalogPath));
        Canvas.ForceUpdateCanvases();
        // Fit once for the saved editor preview; runtime keeps fitting on resize.
        foreach (var menu in game.GetComponentsInChildren<PuzzleMainMenu>(true))
            menu.GetType().GetMethod("FitComposition", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(menu, null);
        EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
        EditorSceneManager.SaveScene(game.gameObject.scene);
        Debug.Log("AUTHORED_SCENE_CONNECTED");
    }

    [MenuItem("Door Puzzle/Refresh selected puzzle bounds")]
    public static void RefreshBounds()
    {
        var board = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInParent<PuzzleBoard>() : null;
        if (!board) throw new InvalidOperationException("Select a puzzle root in Prefab Mode.");
        Undo.RecordObject(board, "Refresh puzzle bounds");
        var bounds = new Bounds(board.Rooms[0].Center, Vector3.zero);
        foreach (var renderer in board.GetComponentsInChildren<SpriteRenderer>(true)) bounds.Encapsulate(renderer.bounds);
        foreach (var door in board.Doors)
        {
            door.RefreshAppearance();
            if (door.IsExit) bounds.Encapsulate(door.Position + (door.Position - door.RoomA.Center).normalized * 0.8f);
        }
        board.BoundsCenter = bounds.center;
        board.BoundsSize = (Vector2)bounds.size + Vector2.one * 0.3f;
        EditorUtility.SetDirty(board);
    }

    [MenuItem("Door Puzzle/Validate saved assets _F8")]
    public static void ValidateAssets()
    {
        var game = Object.FindAnyObjectByType<DoorPuzzleGame>();
        var catalog = (PuzzleCatalog)new SerializedObject(game).FindProperty("catalog").objectReferenceValue;
        ValidateCatalog(catalog);
        foreach (var transform in game.GetComponentsInChildren<Transform>(true))
            Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) == 0, "Scene: Missing Script");
        foreach (var button in game.GetComponentsInChildren<Button>(true))
        {
            Require(button.onClick.GetPersistentEventCount() > 0, button.name + ": no saved action");
            Require(button.onClick.GetPersistentTarget(0), button.name + ": missing target");
        }
        Debug.Log("AUTHORED_ASSETS_OK: " + catalog.Count + " prefab routes, room links, EXIT, wall alignment, saved buttons and no Missing Script.");
    }

    public static void ValidateCatalog(PuzzleCatalog catalog)
    {
        foreach (var entry in catalog.Puzzles)
        {
            var board = entry.Prefab;
            Require(board && board.Rooms.Length > 0 && board.Doors.Length > 0, entry.Title + ": empty board");
            Require(board.Player && board.StartHints, entry.Title + ": missing pawn or hints");
            Require(board.Doors.Count(d => d.IsExit) == 1, entry.Title + ": needs one EXIT");
            foreach (var room in board.Rooms) Require(room && room.SpawnPoint, entry.Title + ": missing room/spawn");
            foreach (var door in board.Doors)
            {
                Require(door && board.Rooms.Contains(door.RoomA), entry.Title + ": invalid RoomA");
                Require(door.IsExit ? door.RoomB == null && !door.IsOneWay : board.Rooms.Contains(door.RoomB) && door.RoomA != door.RoomB,
                    entry.Title + ": invalid RoomB or EXIT direction");
                var a = door.RoomA; float tolerance = 0.02f;
                Require(door.Vertical ? Mathf.Abs(Mathf.Abs(door.Position.x - a.Center.x) - a.Size.x / 2) < tolerance :
                    Mathf.Abs(Mathf.Abs(door.Position.y - a.Center.y) - a.Size.y / 2) < tolerance, entry.Title + ": door off RoomA wall");
                if (door.RoomB)
                {
                    var b = door.RoomB;
                    Require(door.Vertical ? Mathf.Abs(Mathf.Abs(door.Position.x - b.Center.x) - b.Size.x / 2) < tolerance :
                        Mathf.Abs(Mathf.Abs(door.Position.y - b.Center.y) - b.Size.y / 2) < tolerance, entry.Title + ": door off RoomB wall");
                }
            }
            foreach (var transform in board.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) == 0, entry.Title + ": Missing Script");
            Require(board.TestStart && board.TestRoute.Length == board.Doors.Length, entry.Title + ": fill test route");
            var used = new System.Collections.Generic.HashSet<DoorView>();
            RoomView current = board.TestStart;
            foreach (var door in board.TestRoute)
            {
                Require(board.Doors.Contains(door) && used.Add(door) && door.CanTraverseFrom(current), entry.Title + ": broken test route");
                Require(!door.IsExit || used.Count == board.Doors.Length, entry.Title + ": early EXIT in route");
                current = door.OtherRoom(current);
            }
            Require(current == null, entry.Title + ": route does not exit");
        }
    }

    public static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [MenuItem("Door Puzzle/Build Android APK _F6")]
    public static void BuildAndroid()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
        ValidateAssets();
        Directory.CreateDirectory("build");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "build/AuthoredDoorPuzzle.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        string result = "AUTHORED_ANDROID_" + report.summary.result + " errors=" + report.summary.totalErrors + " bytes=" + report.summary.totalSize;
        Directory.CreateDirectory(".utmp/AuthoredVerification");
        File.WriteAllText(".utmp/AuthoredVerification/AndroidBuild.txt", result);
        Debug.Log(result);
    }
}
