using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;

// Проверяем сохранённые ссылки и проходим маршрут без запуска анимации.
public static class PuzzleTools
{
    // F11 проверяет активную кампанию, компоненты сцены и привязки кнопок.
    [MenuItem("Door Puzzle/Validate campaign _F11")]
    public static void ValidateAssets()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<DoorPuzzleGame>();
        Require(game, "Откройте сцену Main");
        var catalog = (PuzzleCatalog)new SerializedObject(game).FindProperty("catalog").objectReferenceValue;
        ValidateCatalog(catalog);
        foreach (var transform in game.GetComponentsInChildren<Transform>(true))
            Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) == 0, "Scene: Missing Script");
        foreach (var button in game.GetComponentsInChildren<Button>(true))
        {
            Require(button.onClick.GetPersistentEventCount() > 0, button.name + ": no saved action");
            Require(button.onClick.GetPersistentTarget(0), button.name + ": missing target");
        }
        Debug.Log("CAMPAIGN_OK: " + catalog.Count + " prefab routes, room links, EXIT, wall alignment, saved buttons and no Missing Script.");
    }

    // Проверяем порядок задач, связи комнат, расположение дверей и контрольный маршрут.
    public static void ValidateCatalog(PuzzleCatalog catalog)
    {
        Require(catalog && catalog.Count == 8, "Expected eight puzzles");
        for (int i = 0; i < catalog.Count; i++)
            Require(catalog.Puzzles[i].Level == i / 4 + 1, "Wrong level order");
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
                // Координата двери должна совпадать с границей комнаты с учётом погрешности вычислений.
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
            Require(board.Rooms.Contains(board.TestStart) && board.TestRoute.Length == board.Doors.Length, entry.Title + ": fill test route");
            // Идём по маршруту от стартовой комнаты. Множество used позволяет заметить повторный проход.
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

    // Перед сборкой APK проверяем сцену, чтобы обнаружить повреждённые ссылки ещё в редакторе.
    [MenuItem("Door Puzzle/Build Android APK _F6")]
    public static void BuildAndroid()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
        if (Application.isBatchMode) EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        ValidateAssets();
        Directory.CreateDirectory("build");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "build/DoorPuzzle-Route.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        string result = "ANDROID_" + report.summary.result + " errors=" + report.summary.totalErrors + " bytes=" + report.summary.totalSize;
        Debug.Log(result);
        Require(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded, result);
    }
}
