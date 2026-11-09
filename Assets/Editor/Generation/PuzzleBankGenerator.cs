using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorPuzzle.EditorGeneration
{
    public static class PuzzleBankGenerator
    {
        public const int DefaultSeed = 20261104;
        public const string MainScene = "Assets/Scenes/Main.unity";

        // Eight parameter profiles preserve the original learning progression.
        // Random seed changes the graph; it does not select one of the eight old prefabs.
        public static PuzzleConfig Profile(int stage, int seed)
        {
            if (stage < 0 || stage > 7) throw new ArgumentOutOfRangeException(nameof(stage));
            bool advanced = stage >= 4;
            // Integer division slows room growth while doors keep increasing.
            int rooms = 3 + stage - stage / 3;
            int doors = stage == 0 ? 4 : stage + 5 + (advanced ? 1 : 0);
            int branches = advanced ? 3 + (stage - 3) / 2 : 1 + stage % 2;
            return new PuzzleConfig(rooms, doors, 0, advanced ? 2 : 1, seed, PuzzleTheme.Sand,
                allowLeafRooms: stage == 0, minRoomDegree: stage == 0 ? 1 : 2,
                minBranchingRooms: branches,
                minWrongStartSurvivalMoves: advanced ? (stage >= 6 ? 4 : 3) : 0,
                atmosphere: advanced ? PuzzleAtmosphere.Dusk : PuzzleAtmosphere.Light,
                roomLayout: !advanced ? PuzzleRoomLayout.Compact : stage % 2 == 0 ? PuzzleRoomLayout.WideRooms : PuzzleRoomLayout.TallRooms,
                minElongatedRooms: advanced ? 2 : 0,
                minDistinctBranchingRooms: advanced ? (stage == 4 ? 1 : stage == 7 ? 3 : 2) : 0,
                oneWayDoorCount: advanced ? (stage >= 6 ? 2 : 1) : 0,
                maxLayoutAspectRatio: advanced ? 1.5f : 0);
        }

        public static PuzzleBank Generate(int baseSeed, int variantsPerStage)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before generating.");
            if (variantsPerStage < 1 || variantsPerStage > 20) throw new ArgumentOutOfRangeException(nameof(variantsPerStage), "Use 1..20 variants per stage.");
            Directory.CreateDirectory("Assets/Prefabs/Generated");
            AssetDatabase.Refresh();
            string folder = AssetDatabase.GenerateUniqueAssetPath("Assets/Prefabs/Generated/Bank_" + baseSeed);
            Directory.CreateDirectory(folder + "/Editor");
            AssetDatabase.Refresh();
            var bank = ScriptableObject.CreateInstance<PuzzleBank>();
            bank.BaseSeed = baseSeed;
            bank.VariantsPerStage = variantsPerStage;
            var variants = new List<PuzzleBank.Variant>();
            var fingerprints = new HashSet<string>();
            try
            {
                for (int stage = 0; stage < 8; stage++)
                for (int variant = 0; variant < variantsPerStage; variant++)
                {
                    bool accepted = false;
                    for (int attempt = 0; attempt < 64; attempt++)
                    {
                        int seed = unchecked(baseSeed + stage * 100003 + variant * 1009 + attempt * 7919);
                        string title = "L" + (stage / 4 + 1) + "P" + (stage % 4 + 1) + "V" + (variant + 1);
                        float progress = (float)variants.Count / (8 * variantsPerStage);
                        if (EditorUtility.DisplayCancelableProgressBar("Generate puzzle bank", title + " seed " + seed, progress))
                            throw new OperationCanceledException("Generation cancelled. Main scene and existing campaigns were not changed; partial output: " + folder);
                        var config = Profile(stage, seed);
                        if (!PuzzleGenerator.TryGenerateExact(config, title, out var data)) continue;
                        var fingerprint = Fingerprint(data);
                        if (!fingerprints.Add(fingerprint)) continue;
                        var starts = PuzzleSolver.FindWinningStarts(data);
                        int arrows = data.Doors.Count(d => d.IsOneWay);
                        if (data.Rooms.Length != config.RoomCount || data.Doors.Length != config.DoorCount || arrows != config.OneWayDoorCount)
                            throw new InvalidOperationException("Generator changed a strict profile: " + title);
                        var saved = PuzzlePrefabBaker.Bake(data, config.Atmosphere, folder + "/" + title + ".prefab");
                        variants.Add(new PuzzleBank.Variant
                        {
                            Stage = stage, Seed = seed, Rooms = data.Rooms.Length, Doors = data.Doors.Length,
                            OneWayDoors = arrows, WinningStarts = starts.Count(s => s),
                            BranchingRooms = Enumerable.Range(0, data.Rooms.Length).Count(r => data.Doors.Count(d => !d.IsExit && d.Touches(r)) >= 3),
                            Fingerprint = fingerprint, Prefab = saved
                        });
                        accepted = true;
                        break;
                    }
                    if (!accepted) throw new InvalidOperationException("Could not find a distinct exact variant for stage " + stage + ". Try fewer variants or another seed. Partial output: " + folder);
                }
                bank.Variants = variants.ToArray();
                bank.Campaigns = new PuzzleCatalog[variantsPerStage];
                for (int v = 0; v < variantsPerStage; v++)
                {
                    var selected = Enumerable.Range(0, 8).Select(s => bank.Variants[s * variantsPerStage + v]).ToArray();
                    var catalog = ScriptableObject.CreateInstance<PuzzleCatalog>();
                    catalog.SaveId = "generated.v" + PuzzleBank.AlgorithmVersion + "." + Hash(string.Join("|", selected.Select(x => x.Fingerprint)));
                    catalog.Puzzles = selected.Select(x => new PuzzleCatalog.Entry
                    {
                        Title = "Level " + (x.Stage / 4 + 1) + " Puzzle " + (x.Stage % 4 + 1),
                        Level = x.Stage / 4 + 1, Prefab = x.Prefab
                    }).ToArray();
                    AssetDatabase.CreateAsset(catalog, folder + "/Campaign_" + (v + 1) + ".asset");
                    bank.Campaigns[v] = catalog;
                }
                AssetDatabase.CreateAsset(bank, folder + "/Editor/Bank.asset");
                AssetDatabase.SaveAssets();
                File.WriteAllText(folder + "/Editor/Generation.csv", Report(bank), new UTF8Encoding(false));
                AssetDatabase.Refresh();
                Debug.Log("PUZZLE_BANK_GENERATED " + bank.Variants.Length + " unique solvable puzzles; " + bank.Campaigns.Length + " campaigns: " + folder);
                return bank;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        public static void Activate(PuzzleCatalog catalog)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before changing campaign.");
            if (!catalog || catalog.Count != 8) throw new InvalidOperationException("The saved selection screen needs exactly eight puzzles.");
            var game = Object.FindAnyObjectByType<DoorPuzzleGame>();
            if (!game || game.gameObject.scene.path != MainScene) throw new InvalidOperationException("Open Main scene first.");
            Undo.RecordObject(game, "Choose puzzle campaign");
            var serialized = new SerializedObject(game);
            serialized.FindProperty("catalog").objectReferenceValue = catalog;
            serialized.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
            EditorSceneManager.SaveScene(game.gameObject.scene);
            Debug.Log("PUZZLE_CAMPAIGN_ACTIVE " + AssetDatabase.GetAssetPath(catalog));
        }

        public static string Fingerprint(LevelDefinition data)
        {
            string Room(int i) => i < 0 ? "OUT" : Point(data.Rooms[i].Center) + "/" + Point(data.Rooms[i].Size);
            var rooms = Enumerable.Range(0, data.Rooms.Length).Select(Room).OrderBy(x => x, StringComparer.Ordinal);
            var doors = data.Doors.Select(d =>
            {
                string a = Room(d.RoomA), b = Room(d.RoomB);
                if (!d.IsOneWay && string.CompareOrdinal(a, b) > 0) (a, b) = (b, a);
                else if (d.Direction == DoorDirection.BToA) (a, b) = (b, a);
                return a + (d.IsOneWay ? ">" : "=") + b + "@" + Point(d.Position);
            }).OrderBy(x => x, StringComparer.Ordinal);
            return Hash(string.Join("|", rooms) + "#" + string.Join("|", doors));
        }

        static string Point(Vector2 p) => Mathf.RoundToInt(p.x * 1000).ToString(CultureInfo.InvariantCulture) + "," + Mathf.RoundToInt(p.y * 1000).ToString(CultureInfo.InvariantCulture);
        static string Hash(string text)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }
        static string Report(PuzzleBank bank)
        {
            var text = new StringBuilder("stage,seed,rooms,doors,oneWayDoors,branchingRooms,winningStarts,prefab,startRoom,doorRoute,fingerprint\n");
            foreach (var v in bank.Variants)
                text.AppendLine($"{v.Stage + 1},{v.Seed},{v.Rooms},{v.Doors},{v.OneWayDoors},{v.BranchingRooms},{v.WinningStarts},{AssetDatabase.GetAssetPath(v.Prefab)},{Array.IndexOf(v.Prefab.Rooms, v.Prefab.TestStart) + 1},\"{string.Join(" ", v.Prefab.TestRoute.Select(d => Array.IndexOf(v.Prefab.Doors, d)))}\",{v.Fingerprint}");
            return text.ToString();
        }
    }
}
