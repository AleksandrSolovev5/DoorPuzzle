using UnityEngine;

// Общие цвета игровых объектов и элементов интерфейса для обеих тем.
public static class PuzzleVisualStyle
{
    public static readonly Color Background = Rgb(238, 231, 220);
    public static readonly Color Surface = Rgb(243, 238, 230);
    public static readonly Color Text = Rgb(63, 58, 55);
    public static readonly Color MutedText = Rgb(110, 103, 98);
    public static readonly Color Border = Rgb(207, 196, 182);
    public static readonly Color Primary = Text;
    public static readonly Color PrimarySoft = Rgb(229, 221, 209);
    public static readonly Color Secondary = Rgb(231, 223, 212);
    public static readonly Color Success = Rgb(58, 116, 107);
    public static readonly Color SuccessSoft = Rgb(223, 234, 227);
    public static readonly Color Danger = Rgb(153, 89, 77);
    public static readonly Color DangerSoft = Rgb(239, 225, 216);
    public static readonly Color Wall = Rgb(62, 59, 57);
    public static readonly Color DoorOpen = Rgb(185, 138, 85);
    public static readonly Color DoorClosed = Rgb(133, 128, 120);
    public static readonly Color OneWayOpen = Rgb(140, 124, 161);
    public static readonly Color OneWayClosed = Rgb(110, 106, 121);
    public static readonly Color OneWayArrow = Rgb(238, 231, 245);
    public static readonly Color ExitOpen = Rgb(78, 154, 145);
    public static readonly Color ExitClosed = Rgb(108, 135, 128);
    public static readonly Color Player = Rgb(90, 115, 168);
    public static readonly Color Shadow = new Color(0.20f, 0.18f, 0.16f, 0.035f);
    public static readonly Color Overlay = new Color(0.16f, 0.15f, 0.14f, 0.48f);

    // Кнопки меню, настроек, выбора задач и результатов используют одинаковые цвета состояний.
    public const float ButtonCornerScale = 1.5f;
    public static readonly Color ButtonHighlight = Rgb(240, 236, 229);
    public static readonly Color ButtonPressed = Rgb(209, 202, 192);
    public static readonly Color ButtonDisabled = Rgb(181, 175, 167);

    private static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);
}
