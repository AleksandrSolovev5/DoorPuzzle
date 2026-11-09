using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DoorPuzzle.EditorGeneration
{
    public sealed class PuzzleGeneratorWindow : EditorWindow
    {
        [SerializeField] int seed = PuzzleBankGenerator.DefaultSeed;
        [SerializeField] int variantsPerStage = 1;
        [SerializeField] PuzzleBank bank;
        [SerializeField] int campaign;
        string status;

        [MenuItem("Door Puzzle/Generate puzzle bank")]
        static void Open() => GetWindow<PuzzleGeneratorWindow>("Puzzle Generator");

        void OnEnable()
        {
            if (bank) return;
            string path = AssetDatabase.FindAssets("t:PuzzleBank").Select(AssetDatabase.GUIDToAssetPath)
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (string.IsNullOrEmpty(path)) return;
            bank = AssetDatabase.LoadAssetAtPath<PuzzleBank>(path);
            seed = bank.BaseSeed;
            variantsPerStage = bank.VariantsPerStage;
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Генерация задач", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Алгоритм создаёт схемы, проверяет решение и сохраняет prefab. В игре генератор не запускается. В кампании 2 уровня по 4 задачи.", MessageType.Info);
            seed = EditorGUILayout.IntField("Seed банка", seed);
            variantsPerStage = EditorGUILayout.IntSlider("Вариантов на ступень", variantsPerStage, 1, 20);
            EditorGUILayout.LabelField("Всего задач", (variantsPerStage * 8).ToString());
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Сгенерировать новый банк"))
                    Run(() => { bank = PuzzleBankGenerator.Generate(seed, variantsPerStage); campaign = 0; status = "Банк сохранён. Выберите кампанию и подключите её к Main."; });
                EditorGUILayout.Space();
                bank = (PuzzleBank)EditorGUILayout.ObjectField("Банк", bank, typeof(PuzzleBank), false);
                if (bank && bank.Campaigns != null && bank.Campaigns.Length > 0)
                {
                    campaign = EditorGUILayout.IntSlider("Кампания", campaign + 1, 1, bank.Campaigns.Length) - 1;
                    if (GUILayout.Button("Подключить кампанию и сохранить Main"))
                        Run(() => { PuzzleBankGenerator.Activate(bank.Campaigns[campaign]); status = "Кампания подключена. Нажмите Play."; });
                    if (GUILayout.Button("Проверить банк"))
                        Run(() => { PuzzleBankVerification.Validate(bank); status = "Ссылки, маршруты и повторяемость проверены."; });
                    if (GUILayout.Button("Показать банк в Project")) { Selection.activeObject = bank; EditorGUIUtility.PingObject(bank); }
                }
                if (GUILayout.Button("Вернуть исходные восемь задач"))
                    Run(() => { PuzzleBankGenerator.Activate(AssetDatabase.LoadAssetAtPath<PuzzleCatalog>(AuthoredPuzzleTools.CatalogPath)); status = "Исходная кампания восстановлена."; });
            }
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.None);
            EditorGUILayout.HelpBox("Seed повторяет результат при той же версии алгоритма и настройках. Сложность задана параметрами; фактическое время прохождения нужно измерять на игроках. Прогресс каждой кампании сохраняется отдельно.", MessageType.Info);
        }

        void Run(Action action)
        {
            try { action(); }
            catch (OperationCanceledException error) { status = error.Message; }
            catch (Exception error) { status = error.Message; Debug.LogException(error); }
        }
    }
}
