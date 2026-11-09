using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorPuzzle.EditorGeneration
{
    [InitializeOnLoad]
    public static class PuzzleBankVerification
    {
        const string BatchKey = "DoorPuzzle.Generation.Batch";
        const string BankKey = "DoorPuzzle.Generation.Bank";
        static readonly BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly Stack<IEnumerator> routines = new Stack<IEnumerator>();
        static DoorPuzzleGame game;
        static PuzzleCatalog originalCatalog, testCatalog;
        static PuzzleProgress originalProgress;
        static float originalTimeScale;
        static int originalSaved, campaignSaved;
        static string resultPath = ".utmp/EditorGenerationVerification.txt";

        static PuzzleBankVerification()
        {
            // A script refresh can reload the domain while the batch editor is already playing.
            EditorApplication.delayCall += ResumeBatch;
            EditorApplication.update += ResumeBatch;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(BatchKey, false))
                    EditorApplication.delayCall += ResumeBatch;
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(BatchKey + ".Exit", -1) >= 0)
                {
                    int code = SessionState.GetInt(BatchKey + ".Exit", 1);
                    SessionState.SetInt(BatchKey + ".Exit", -1);
                    EditorApplication.Exit(code);
                }
            };
        }

        static void ResumeBatch()
        {
            if (SessionState.GetBool(BatchKey, false) && EditorApplication.isPlaying && !EditorApplication.isCompiling && routines.Count == 0)
                Start(AssetDatabase.LoadAssetAtPath<PuzzleBank>(SessionState.GetString(BankKey, "")));
        }

        public static void Validate(PuzzleBank bank)
        {
            Require(bank && bank.Version == PuzzleBank.AlgorithmVersion, "Missing or incompatible bank");
            Require(bank.Variants.Length == bank.VariantsPerStage * 8, "Incomplete bank");
            Require(bank.Campaigns.Length == bank.VariantsPerStage, "Incomplete campaigns");
            var unique = new HashSet<string>();
            foreach (var v in bank.Variants)
            {
                var profile = PuzzleBankGenerator.Profile(v.Stage, v.Seed);
                Require(PuzzleGenerator.TryGenerateExact(profile, v.Prefab.name, out var regenerated), "Cannot reproduce seed " + v.Seed);
                Require(PuzzleBankGenerator.Fingerprint(regenerated) == v.Fingerprint && unique.Add(v.Fingerprint), "Repeated or nonreproducible graph");
                Require(PuzzleBankGenerator.Fingerprint(Definition(v.Prefab)) == v.Fingerprint, "Saved prefab differs from generated graph");
                Require(v.Rooms == profile.RoomCount && v.Doors == profile.DoorCount && v.OneWayDoors == profile.OneWayDoorCount, "Relaxed difficulty profile");
                Require(v.WinningStarts == PuzzleSolver.FindWinningStarts(regenerated).Count(x => x), "Wrong winning-start count");
                Require(PuzzleSolver.HasMeaningfulOneWayDoors(regenerated, PuzzleSolver.FindWinningStarts(regenerated)), "Redundant arrow");
                foreach (var room in v.Prefab.Rooms)
                {
                    Require(room.Contains(room.SpawnPoint.position), "Spawn outside room");
                    foreach (var other in v.Prefab.Rooms.Where(r => r != room))
                        Require(Mathf.Abs(room.Center.x - other.Center.x) >= (room.Size.x + other.Size.x) / 2 - .01f ||
                            Mathf.Abs(room.Center.y - other.Center.y) >= (room.Size.y + other.Size.y) / 2 - .01f, "Overlapping rooms");
                }
                foreach (var wall in v.Prefab.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.name == "Wall"))
                foreach (var door in v.Prefab.Doors)
                {
                    var b = wall.bounds;
                    Vector2 gap = door.Vertical ? new Vector2(.04f, DoorView.Width - .03f) : new Vector2(DoorView.Width - .03f, .04f);
                    Require(!b.Intersects(new Bounds(door.Position, new Vector3(gap.x, gap.y, .01f))), "Wall blocks a door");
                }
            }
            foreach (var campaign in bank.Campaigns)
            {
                AuthoredPuzzleTools.ValidateCatalog(campaign);
                Require(campaign.Count == 8 && campaign.Puzzles.Take(4).All(p => p.Level == 1) && campaign.Puzzles.Skip(4).All(p => p.Level == 2), "Campaign ordering");
                Require(campaign.SaveKey != PuzzleProgress.SaveKey, "Campaign shares legacy progress");
            }
            Require(bank.Campaigns.Select(c => c.SaveKey).Distinct().Count() == bank.Campaigns.Length, "Campaign progress collision");
            Debug.Log("PUZZLE_BANK_VALID " + bank.Variants.Length + " distinct graphs, reproducible seeds, saved geometry, meaningful arrows and full solutions.");
        }

        [MenuItem("Door Puzzle/Validate project _F11")]
        public static void ValidateProject()
        {
            const string reportPath = ".utmp/ProjectVerification.txt";
            Directory.CreateDirectory(".utmp");
            try
            {
                var banks = AssetDatabase.FindAssets("t:PuzzleBank").Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<PuzzleBank>).ToArray();
                foreach (var bank in banks) Validate(bank);
                AuthoredPuzzleTools.ValidateCatalog(AssetDatabase.LoadAssetAtPath<PuzzleCatalog>(AuthoredPuzzleTools.CatalogPath));
                AuthoredPuzzleTools.ValidateAssets();
                string report = "PROJECT_VALID: " + banks.Length + " banks, " + banks.Sum(b => b.Variants.Length) +
                    " generated puzzles, original campaign and active Main scene; seeds, geometry, routes and saved UI links verified.";
                File.WriteAllText(reportPath, report);
                Debug.Log(report);
            }
            catch (Exception error) { File.WriteAllText(reportPath, "PROJECT_INVALID: " + error); throw; }
        }

        public static void BatchValidateProject()
        {
            EditorSceneManager.OpenScene(PuzzleBankGenerator.MainScene);
            ValidateProject();
        }

        static LevelDefinition Definition(PuzzleBoard board)
        {
            var rooms = board.Rooms.Select(r => new RoomDefinition(r.Center, r.Size)).ToArray();
            var doors = board.Doors.Select(d => new DoorDefinition(Array.IndexOf(board.Rooms, d.RoomA),
                d.RoomB ? Array.IndexOf(board.Rooms, d.RoomB) : -1, d.Position, d.Vertical, d.IsExit, d.Direction)).ToArray();
            return new LevelDefinition(board.name, rooms, doors, 5, Color.white, board.Atmosphere);
        }

        // Run with Unity -batchmode -projectPath ... -executeMethod ...BatchGenerateAndCheck.
        // Do not pass -quit: this test waits for real Play Mode coroutines.
        public static void BatchGenerateAndCheck()
        {
            try
            {
                EditorSceneManager.OpenScene(PuzzleBankGenerator.MainScene);
                var bank = PuzzleBankGenerator.Generate(PuzzleBankGenerator.DefaultSeed, 1);
                Validate(bank);
                PuzzleBankGenerator.Activate(bank.Campaigns[0]);
                SessionState.SetString(BankKey, AssetDatabase.GetAssetPath(bank));
                SessionState.SetBool(BatchKey, true);
                EditorApplication.isPlaying = true;
            }
            catch (Exception error) { File.WriteAllText(resultPath, "FAILED " + error); Debug.LogException(error); EditorApplication.Exit(1); }
        }

        public static void BatchCheckExisting()
        {
            try
            {
                EditorSceneManager.OpenScene(PuzzleBankGenerator.MainScene);
                string path = AssetDatabase.FindAssets("t:PuzzleBank").Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x).First();
                var bank = AssetDatabase.LoadAssetAtPath<PuzzleBank>(path);
                ValidateProject();
                SessionState.SetString(BankKey, path);
                SessionState.SetBool(BatchKey, true);
                EditorApplication.isPlaying = true;
            }
            catch (Exception error) { File.WriteAllText(resultPath, "FAILED " + error); Debug.LogException(error); EditorApplication.Exit(1); }
        }

        public static void BatchBuildAndroid()
        {
            EditorSceneManager.OpenScene(PuzzleBankGenerator.MainScene);
            AuthoredPuzzleTools.ValidateAssets();
            Directory.CreateDirectory("build");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { PuzzleBankGenerator.MainScene },
                locationPathName = "build/GeneratedDoorPuzzle.apk", target = BuildTarget.Android, options = BuildOptions.None
            });
            string result = "GENERATED_ANDROID_" + report.summary.result + " errors=" + report.summary.totalErrors;
            File.WriteAllText(".utmp/GeneratedAndroidBuild.txt", result);
            Debug.Log(result);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new InvalidOperationException(result);
        }

        public static void OpenForReview()
        {
            EditorSceneManager.OpenScene(PuzzleBankGenerator.MainScene);
            string path = AssetDatabase.FindAssets("t:PuzzleBank").Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x).First();
            Validate(AssetDatabase.LoadAssetAtPath<PuzzleBank>(path));
            EditorWindow.GetWindow<PuzzleGeneratorWindow>("Puzzle Generator").Show();
        }

        [MenuItem("Door Puzzle/Check generated bank in Play")]
        static void SelectedBank()
        {
            var bank = Selection.activeObject as PuzzleBank;
            if (!bank) throw new InvalidOperationException("Select the generated Editor/Bank.asset in Project, then enter Play.");
            Start(bank);
        }

        [MenuItem("Door Puzzle/Check active bank in Play _F12")]
        static void ActiveBank()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play first.");
            var activeGame = Object.FindAnyObjectByType<DoorPuzzleGame>();
            var activeCatalog = (PuzzleCatalog)new SerializedObject(activeGame).FindProperty("catalog").objectReferenceValue;
            var bank = AssetDatabase.FindAssets("t:PuzzleBank").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<PuzzleBank>).FirstOrDefault(b => b.Campaigns.Contains(activeCatalog));
            if (!bank) throw new InvalidOperationException("The active campaign is not from a generated bank. Use F9 for the original campaign.");
            Start(bank);
        }

        static T Get<T>(string name) => (T)typeof(DoorPuzzleGame).GetField(name, Flags).GetValue(game);
        static void Set(string name, object value) => typeof(DoorPuzzleGame).GetField(name, Flags).SetValue(game, value);
        static object Call(string name, params object[] args) => typeof(DoorPuzzleGame).GetMethod(name, Flags).Invoke(game, args);
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

        static void Start(PuzzleBank bank)
        {
            try
            {
                Require(EditorApplication.isPlaying && routines.Count == 0, "Enter Play and wait for previous checks");
                game = Object.FindAnyObjectByType<DoorPuzzleGame>();
                originalCatalog = Get<PuzzleCatalog>("catalog");
                originalProgress = Get<PuzzleProgress>("progress");
                if (originalProgress == null) originalProgress = new PuzzleProgress(originalCatalog.Count, PlayerPrefs.GetInt(originalCatalog.SaveKey, 0), _ => { });
                originalSaved = PlayerPrefs.GetInt(PuzzleProgress.SaveKey, 0);
                campaignSaved = PlayerPrefs.GetInt(originalCatalog.SaveKey, 0);
                originalTimeScale = Time.timeScale;
                Time.timeScale = 30;
                testCatalog = ScriptableObject.CreateInstance<PuzzleCatalog>();
                testCatalog.Puzzles = bank.Variants.Select(v => new PuzzleCatalog.Entry { Title = v.Prefab.name, Level = v.Stage / 4 + 1, Prefab = v.Prefab }).ToArray();
                Set("catalog", testCatalog);
                var progress = new PuzzleProgress(testCatalog.Count, testCatalog.Count, _ => { });
                Set("progress", progress);
                Get<PuzzleUI>("ui").Initialize(progress);
                routines.Push(PlayAll());
                EditorApplication.update += Tick;
            }
            catch (Exception error) { Finish(error); }
        }

        static void Tick()
        {
            try
            {
                Require(EditorApplication.isPlaying, "Play stopped during checks");
                if (routines.Peek().MoveNext())
                {
                    if (routines.Peek().Current is IEnumerator nested) routines.Push(nested);
                }
                else { routines.Pop(); if (routines.Count == 0) Finish(null); }
            }
            catch (Exception error) { Finish(error); }
        }

        static IEnumerator PlayAll()
        {
            for (int i = 0; i < testCatalog.Count; i++)
            {
                Debug.Log("PUZZLE_BANK_PLAY " + (i + 1) + "/" + testCatalog.Count);
                game.ReturnHome(); game.OpenPuzzleSelection(); game.SelectPuzzle(i);
                var board = Get<PuzzleBoard>("level");
                Require(board && board.ClosedCount == 0, "Load failed " + i);
                yield return null; yield return null;
                var area = Get<PuzzleUI>("ui").GameplayScreenArea(testCatalog.Puzzles[i].Level == 2);
                var camera = Get<Camera>("mainCamera");
                foreach (float x in new[] { -.5f, .5f }) foreach (float y in new[] { -.5f, .5f })
                {
                    var corner = board.BoundsCenter + Vector2.Scale(board.BoundsSize, new Vector2(x, y));
                    Vector2 screen = camera.WorldToScreenPoint(corner);
                    Require(screen.x >= area.xMin - 1 && screen.x <= area.xMax + 1 && screen.y >= area.yMin - 1 && screen.y <= area.yMax + 1, "Layout clipped " + i);
                }
                Call("TryChooseStartRoom", board.TestStart.Center);
                int count = 0;
                foreach (var door in board.TestRoute)
                {
                    Require((bool)Call("TryMoveThroughDoor", door.Index), "Route rejected " + i + "/" + count);
                    Require(!(bool)Call("TryMoveThroughDoor", door.Index), "Busy guard failed");
                    double deadline = EditorApplication.timeSinceStartup + 10;
                    while (Get<bool>("busy")) { Require(EditorApplication.timeSinceStartup < deadline, "Move timeout"); yield return null; }
                    Require(door.IsClosed && board.ClosedCount == ++count, "Wrong door closed");
                    Require(!(bool)Call("TryMoveThroughDoor", door.Index), "Reused door");
                }
                var expected = i == testCatalog.Count - 1 ? PuzzleGameState.GameComplete :
                    testCatalog.Puzzles[i + 1].Level != testCatalog.Puzzles[i].Level ? PuzzleGameState.LevelComplete : PuzzleGameState.PuzzleComplete;
                Require(Get<PuzzleGameState>("state") == expected, "Wrong completion state " + i);
                if (expected == PuzzleGameState.PuzzleComplete) game.NextPuzzle();
                else if (expected == PuzzleGameState.LevelComplete) game.NextLevel();
                else game.StartGame();
                Require(Get<PuzzleGameState>("state") == PuzzleGameState.ChooseStartRoom, "Next transition failed");
                game.RestartPuzzle();
                Require(Get<PuzzleBoard>("level").ClosedCount == 0, "Restart failed");
            }
            Require(PlayerPrefs.GetInt(PuzzleProgress.SaveKey, 0) == originalSaved && PlayerPrefs.GetInt(originalCatalog.SaveKey, 0) == campaignSaved, "Real progress changed");
        }

        static void Finish(Exception error)
        {
            int count = testCatalog ? testCatalog.Count : 0;
            EditorApplication.update -= Tick;
            routines.Clear();
            Time.timeScale = originalTimeScale;
            if (game && originalCatalog)
            {
                game.ReturnHome(); Set("catalog", originalCatalog); Set("progress", originalProgress);
                Get<PuzzleUI>("ui").Initialize(originalProgress);
            }
            if (testCatalog) Object.DestroyImmediate(testCatalog);
            string result = error == null ? "EDITOR_GENERATION_OK: " + count + " real-controller winning routes, guards, transitions, restart, layouts; original and campaign progress unchanged. Bank: " + SessionState.GetString(BankKey, "") : "EDITOR_GENERATION_FAILED: " + error;
            File.WriteAllText(resultPath, result);
            if (error == null) Debug.Log(result); else Debug.LogException(error);
            if (SessionState.GetBool(BatchKey, false))
            {
                SessionState.SetBool(BatchKey, false);
                SessionState.SetInt(BatchKey + ".Exit", error == null ? 0 : 1);
                EditorApplication.isPlaying = false;
            }
        }
    }
}
