using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// Панели и надписи сохранены в Main. Контроллер передаёт сюда состояние игры и прогресс.
public sealed class PuzzleUI : MonoBehaviour
{

    private readonly List<RaycastResult> pointerHits = new List<RaycastResult>();
    [SerializeField] private List<RectTransform> safeAreas = new List<RectTransform>();
    [SerializeField] private List<Text> contextLabels = new List<Text>();
    [SerializeField] private List<Graphic> gameplayButtonInk = new List<Graphic>();
    [SerializeField] private Text levelText;
    [SerializeField] private Text puzzleText;
    [SerializeField] private Text doorsText;
    [SerializeField] private Text levelCompleteText;
    [SerializeField] private Text chooseStartText;
    [SerializeField] private Image headerRule;
    [SerializeField] private Canvas uiCanvas;
    [SerializeField] private GameObject chooseStartHint;
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject gameplayPanel;
    [SerializeField] private GameObject puzzleCompletePanel;
    [SerializeField] private GameObject losePanel;
    [SerializeField] private GameObject levelCompletePanel;
    [SerializeField] private GameObject gameCompletePanel;
    [SerializeField] private GameObject puzzleSelectionPanel;
    [SerializeField] private PuzzleSelectionView puzzleSelection;
    [SerializeField] private GameObject[] panels;
    private Rect lastSafeArea;
    private int lastWidth = -1;
    private int lastHeight = -1;

    public void Initialize(PuzzleProgress progress) => puzzleSelection.Initialize(progress);

    public void SetProgress(int levelNumber, int puzzleNumber, int puzzleCount,
        int closed, int doorCount)
    {
        levelText.text = "LEVEL " + levelNumber;
        puzzleText.text = "PUZZLE " + puzzleNumber + "/" + puzzleCount;
        doorsText.text = "Doors " + closed + "/" + doorCount;
        levelCompleteText.text = "LEVEL " + levelNumber + " COMPLETE";
        foreach (Text label in contextLabels)
            label.text = "LEVEL " + levelNumber + "  /  PUZZLE " + puzzleNumber + "/" + puzzleCount;
    }

    public void SetGameplayPalette(PuzzlePalette palette)
    {
        levelText.color = palette.MutedText;
        puzzleText.color = palette.HeaderText;
        doorsText.color = palette.MutedText;
        headerRule.color = palette.HeaderRule;
        chooseStartText.color = palette.HintText;
        foreach (Graphic ink in gameplayButtonInk) ink.color = palette.MutedText;
    }

    public float PixelScale => uiCanvas.scaleFactor;

    public Rect GameplayScreenArea(bool spacious = false)
    {
        // Из безопасной области экрана вычитаем место для счётчиков и нижних кнопок.
        // Масштаб Canvas переводит отступы интерфейса в пиксели экрана.
        float scale = uiCanvas.scaleFactor;
        Rect safe = Screen.safeArea;
        float side = Mathf.Min((spacious ? 20f : 60f) * scale, safe.width * 0.12f);
        float top = spacious ? 300f * scale : Mathf.Min(310f * scale, safe.height * 0.28f);
        float bottom = spacious ? 158f * scale : Mathf.Min(174f * scale, safe.height * 0.18f);
        return new Rect(safe.xMin + side, safe.yMin + bottom,
            Mathf.Max(1f, safe.width - side * 2f), Mathf.Max(1f, safe.height - top - bottom));
    }

    // Выбор старта и движение используют одну панель. Подсказка видна только до выбора комнаты.
    public void ShowState(PuzzleGameState state)
    {
        GameObject activePanel;
        switch (state)
        {
            case PuzzleGameState.ChooseStartRoom:
            case PuzzleGameState.Playing:
                activePanel = gameplayPanel;
                break;
            case PuzzleGameState.PuzzleComplete:
                activePanel = puzzleCompletePanel;
                break;
            case PuzzleGameState.Lose:
                activePanel = losePanel;
                break;
            case PuzzleGameState.LevelComplete:
                activePanel = levelCompletePanel;
                break;
            case PuzzleGameState.GameComplete:
                activePanel = gameCompletePanel;
                break;
            case PuzzleGameState.PuzzleSelection:
                puzzleSelection.Refresh();
                activePanel = puzzleSelectionPanel;
                break;
            default:
                activePanel = mainMenuPanel;
                break;
        }

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
        foreach (GameObject panel in panels)
            panel.SetActive(panel == activePanel);
        chooseStartHint.SetActive(state == PuzzleGameState.ChooseStartRoom);
    }

    // Проверяем попадание в интерфейс сразу в точке касания, чтобы нажатие кнопки не вызвало ход.
    public bool IsPointerOverUI(Vector2 screenPosition)
    {
        if (EventSystem.current == null) return false;
        PointerEventData pointer = new PointerEventData(EventSystem.current);
        pointer.position = screenPosition;
        pointerHits.Clear();
        EventSystem.current.RaycastAll(pointer, pointerHits);
        return pointerHits.Count > 0;
    }

    private void LateUpdate()
    {
        UpdateSafeAreas();
    }

    // Переводим безопасные границы экрана в доли ширины и высоты для привязки панелей.
    private void UpdateSafeAreas()
    {
        if (Screen.width <= 0 || Screen.height <= 0) return;
        Rect area = Screen.safeArea;
        if (Screen.width == lastWidth && Screen.height == lastHeight && area == lastSafeArea)
            return;
        lastWidth = Screen.width;
        lastHeight = Screen.height;
        lastSafeArea = area;
        Vector2 min = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        Vector2 max = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        foreach (RectTransform rect in safeAreas)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }

}
