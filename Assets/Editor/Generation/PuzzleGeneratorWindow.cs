using System;
using System.IO;
using DoorPuzzle.EditorGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Окно редактора для создания и подключения кампании. На телефоне генератор не запускается.
public sealed class PuzzleGeneratorWindow : EditorWindow
{
    [SerializeField] private int seed = 20261104;
    [SerializeField] private PuzzleCatalog campaign;

    [MenuItem("Door Puzzle/Generate campaign")]
    static void Open() => GetWindow<PuzzleGeneratorWindow>("Генерация задач");

    void OnEnable()
    {
        minSize = new Vector2(410, 340);
    }

    static void Row(string task, string rooms, string doors, string arrows, string branches)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(task, GUILayout.Width(60));
            GUILayout.Label(rooms, GUILayout.Width(70));
            GUILayout.Label(doors, GUILayout.Width(55));
            GUILayout.Label(arrows, GUILayout.Width(85));
            GUILayout.Label(branches);
        }
    }

    void OnGUI()
    {
        seed = EditorGUILayout.IntField("Seed кампании", seed);
        Row("Задача", "Комнаты", "Двери", "Стрелки", "Развилки (мин.)");
        // Таблица показывает те же параметры, с которыми будет создаваться каждая задача.
        for (int i = 0; i < 8; i++)
        {
            var config = new PuzzleConfig(i, seed);
            Row($"{i / 4 + 1}.{i % 4 + 1}", config.Rooms.ToString(), config.Doors.ToString(),
                config.OneWayDoors.ToString(), config.MinBranchingRooms.ToString());
        }
        EditorGUILayout.HelpBox("Выход входит в число дверей. Новая кампания подключается отдельно.", MessageType.Info);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Создать 8 задач в новой папке"))
                campaign = Generate(seed);
            campaign = (PuzzleCatalog)EditorGUILayout.ObjectField("Кампания", campaign, typeof(PuzzleCatalog), false);
            if (campaign && GUILayout.Button("Подключить кампанию и сохранить Main"))
                Activate(campaign);
        }
    }

    // Собираем кампанию в новой папке. Текущая сцена продолжает использовать прежний каталог.
    public static PuzzleCatalog Generate(int seed)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first");
        const string parent = "Assets/Prefabs/Generated";
        string folder = AssetDatabase.GenerateUniqueAssetPath(parent + "/Campaign_" + seed);
        string guid = AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        if (string.IsNullOrEmpty(guid)) throw new IOException("Не удалось создать папку кампании");
        folder = AssetDatabase.GUIDToAssetPath(guid);
        var catalog = CreateInstance<PuzzleCatalog>();
        // Кампании с одинаковым seed и версией алгоритма используют общий прогресс.
        catalog.SaveId = "route.v1." + seed;
        catalog.Puzzles = new PuzzleCatalog.Entry[8];
        try
        {
            for (int i = 0; i < catalog.Count; i++)
            {
                // Например, индекс 4 даёт уровень 2 и первую задачу внутри него.
                int level = i / 4 + 1;
                int number = i % 4 + 1;
                var config = new PuzzleConfig(i, seed);
                var plan = PuzzleGenerator.Generate(config);
                var theme = level == 1 ? PuzzleAtmosphere.Light : PuzzleAtmosphere.Dusk;
                var board = PuzzlePrefabBaker.Bake(plan, theme, $"{folder}/L{level}P{number}.prefab");
                catalog.Puzzles[i] = new PuzzleCatalog.Entry
                {
                    Level = level, Title = $"Level {level} Puzzle {number}", Prefab = board
                };
            }
            PuzzleTools.ValidateCatalog(catalog);
            AssetDatabase.CreateAsset(catalog, folder + "/Campaign.asset");
            AssetDatabase.SaveAssets();
            Selection.activeObject = catalog;
            return catalog;
        }
        catch
        {
            // При ошибке удаляем только папку этой попытки.
            if (AssetDatabase.AssetPathToGUID(folder) == guid) AssetDatabase.DeleteAsset(folder);
            throw;
        }
    }

    // После проверки меняем ссылку Catalog у контроллера и сохраняем сцену Main.
    public static void Activate(PuzzleCatalog catalog)
    {
        var game = UnityEngine.Object.FindAnyObjectByType<DoorPuzzleGame>();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !game || game.gameObject.scene.path != "Assets/Scenes/Main.unity")
            throw new InvalidOperationException("Откройте Main и остановите Play.");
        PuzzleTools.ValidateCatalog(catalog);
        var settings = new SerializedObject(game);
        settings.FindProperty("catalog").objectReferenceValue = catalog;
        settings.ApplyModifiedProperties();
        if (!EditorSceneManager.SaveScene(game.gameObject.scene)) throw new IOException("Не удалось сохранить Main");
    }
}
