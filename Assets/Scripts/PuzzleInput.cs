using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Следим за одним пальцем или мышью до отпускания. События интерфейса пропускаем.
public sealed class PuzzleInput
{
    private bool active;
    private TouchControl finger;
    private int fingerId;
    private Vector2 origin;
    private float maxDistance;

    public void Cancel()
    {
        active = false;
        finger = null;
    }

    // Возвращаем начало, конец и максимальное смещение только после завершения жеста вне интерфейса.
    public bool Read(PuzzleUI ui, out Vector2 start, out Vector2 end, out float distance)
    {
        start = end = Vector2.zero;
        distance = 0;
        if (!active && !Begin(ui)) return false;

        if (finger != null)
        {
            // Если устройство сменилось, палец другой или касание отменено, сбрасываем жест.
            if (finger.device != Touchscreen.current || finger.touchId.ReadValue() != fingerId ||
                finger.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled)
            {
                Cancel();
                return false;
            }
        }
        else if (Mouse.current == null)
        {
            Cancel();
            return false;
        }

        ButtonControl press = finger != null ? finger.press : Mouse.current.leftButton;
        start = origin;
        end = finger != null ? finger.position.ReadValue() : Mouse.current.position.ReadValue();
        // Даже если палец вернулся к началу, длинное движение не должно считаться нажатием.
        maxDistance = Mathf.Max(maxDistance, Vector2.Distance(start, end));
        if (press.isPressed && !press.wasReleasedThisFrame) return false;

        distance = maxDistance;
        Cancel();
        return press.wasReleasedThisFrame && !ui.IsPointerOverUI(end);
    }

    // Сначала ищем новое касание. Пока экран занят пальцем, ввод мыши пропускаем.
    private bool Begin(PuzzleUI ui)
    {
        bool touching = false;
        if (Touchscreen.current != null)
        {
            foreach (var touch in Touchscreen.current.touches)
            {
                touching |= touch.press.isPressed || touch.press.wasReleasedThisFrame;
                if (!touch.press.wasPressedThisFrame) continue;
                finger = touch;
                fingerId = touch.touchId.ReadValue();
                origin = touch.startPosition.ReadValue();
                break;
            }
        }
        if (finger == null)
        {
            if (touching || Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                return false;
            origin = Mouse.current.position.ReadValue();
        }
        if (ui.IsPointerOverUI(origin))
        {
            Cancel();
            return false;
        }
        active = true;
        maxDistance = 0;
        return true;
    }
}
