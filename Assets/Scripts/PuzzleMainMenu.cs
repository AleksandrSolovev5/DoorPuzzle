using UnityEngine;
using UnityEngine.EventSystems;

// Кнопки меню связаны с методами через On Click в сцене Main.
public sealed class PuzzleMainMenu : MonoBehaviour
{
    [SerializeField] private RectTransform composition;
    [SerializeField] private CanvasGroup menuInteraction;
    [SerializeField] private GameObject settingsPanel;
    private void LateUpdate()
    {
        FitComposition();
    }

    // Подбираем единый масштаб по ширине и высоте, сохраняя пропорции меню.
    private void FitComposition()
    {
        if (composition == null) return;
        Rect available = ((RectTransform)transform).rect;
        float scale = Mathf.Min(available.width / 1080f, available.height / 1920f);
        composition.localScale = Vector3.one * Mathf.Max(0.01f, scale);
    }

    // Пока открыты настройки, блокируем нажатия на кнопки под окном.
    public void OpenSettings()
    {
        menuInteraction.interactable = false;
        menuInteraction.blocksRaycasts = false;
        settingsPanel.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void CloseSettings()
    {
        settingsPanel.SetActive(false);
        menuInteraction.interactable = true;
        menuInteraction.blocksRaycasts = true;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private void OnDisable()
    {
        if (settingsPanel != null) CloseSettings();
    }

}
