using System.Collections;
using UnityEngine;

// Дверь соединяет две комнаты. У выхода ссылка RoomB пустая.
public sealed class DoorView : MonoBehaviour
{
    public const float Width = 0.6f;
    public RoomView RoomA;
    [Tooltip("For EXIT leave RoomB empty. Null means outside the house.")]
    public RoomView RoomB;
    public bool IsExit;
    public DoorDirection Direction;
    public bool Vertical;
    [SerializeField] private SpriteRenderer drawing;
    [SerializeField] private Transform hinge;
    [SerializeField] private SpriteRenderer directionArrow;
    public int Index { get; set; }
    public bool IsClosed { get; private set; }
    public Vector2 Position => transform.position;
    public bool IsOneWay => Direction != DoorDirection.Bidirectional;
    public RoomView AllowedFromRoom => Direction == DoorDirection.BToA ? RoomB : RoomA;
    public bool Touches(RoomView room) => room != null && (RoomA == room || RoomB == room);
    public RoomView OtherRoom(RoomView room) => RoomA == room ? RoomB : RoomA;
    // Здесь проверяем связь с комнатой и направление. Закрыта ли дверь, проверяет вызывающий код.
    public bool CanTraverseFrom(RoomView room) => Touches(room) && (!IsOneWay || room == AllowedFromRoom);
    private float openAngle;
    private float closedAngle;
    private Color openColor;
    private Color closedColor;

    private void Awake() { IsClosed = false; RefreshAppearance(); }
    private void OnValidate() { if (!Application.isPlaying) RefreshAppearance(); }

    // Обновляем положение петли, поворот створки и цвет в зависимости от типа двери.
    public void RefreshAppearance()
    {
        if (!RoomA || !hinge || !drawing) return;
        closedAngle = Vertical ? 90 : 0;
        openAngle = Vertical ? (Position.x > RoomA.Center.x ? 15 : 165) : 75;
        if (IsExit && !Vertical && Position.y > RoomA.Center.y) openAngle = -75;
        openColor = IsExit ? PuzzleVisualStyle.ExitOpen : IsOneWay ? PuzzleVisualStyle.OneWayOpen : PuzzleVisualStyle.DoorOpen;
        closedColor = IsExit ? PuzzleVisualStyle.ExitClosed : IsOneWay ? PuzzleVisualStyle.OneWayClosed : PuzzleVisualStyle.DoorClosed;
        hinge.localPosition = Vertical ? new Vector3(0, -Width * 0.5f, 0) : new Vector3(-Width * 0.5f, 0, 0);
        hinge.localRotation = Quaternion.Euler(0, 0, IsClosed ? closedAngle : openAngle);
        drawing.color = IsClosed ? closedColor : openColor;
        if (!directionArrow) return;
        directionArrow.gameObject.SetActive(IsOneWay && !IsExit && RoomB);
        if (RoomB)
        {
            // Вектор от разрешённого входа к выходу задаёт угол поворота стрелки.
            Vector2 movement = Direction == DoorDirection.AToB ? RoomB.Center - RoomA.Center : RoomA.Center - RoomB.Center;
            Vector2 normal = Vertical ? new Vector2(Mathf.Sign(movement.x), 0) : new Vector2(0, Mathf.Sign(movement.y));
            directionArrow.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg);
        }
        SetArrowProgress(IsClosed ? 1 : 0);
    }

    private void SetArrowProgress(float progress)
    {
        if (!directionArrow) return;
        Color color = PuzzleVisualStyle.OneWayArrow;
        color.a = Mathf.Lerp(1, 0.45f, progress);
        directionArrow.color = color;
    }

    // Плавно поворачиваем створку и меняем цвет. В конце анимации отмечаем дверь закрытой.
    public IEnumerator AnimateClosed(float duration)
    {
        if (IsClosed) yield break;
        float elapsed = 0;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / duration));
            hinge.localRotation = Quaternion.Euler(0, 0, Mathf.LerpAngle(openAngle, closedAngle, t));
            drawing.color = Color.Lerp(openColor, closedColor, t);
            SetArrowProgress(t);
            yield return null;
        }
        IsClosed = true;
        hinge.localRotation = Quaternion.Euler(0, 0, closedAngle);
        drawing.color = closedColor;
        SetArrowProgress(1);
    }
}
