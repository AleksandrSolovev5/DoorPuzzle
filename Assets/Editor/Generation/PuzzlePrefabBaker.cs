using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorPuzzle.EditorGeneration
{
    // Превращаем клетки маршрута в комнаты, стены и двери Unity.
    internal static class PuzzlePrefabBaker
    {
        const string Templates = "Assets/Prefabs/Authored/";

        // Создаём экземпляр общего шаблона, сохраняя связь с исходным префабом Unity.
        static GameObject Instance(string name, Transform parent)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Templates + name + ".prefab");
            if (!asset) throw new InvalidOperationException("Missing template: " + name);
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            copy.transform.SetParent(parent, false);
            return copy;
        }

        // Собираем поле на временном объекте. После сохранения префаба удаляем его из сцены.
        public static PuzzleBoard Bake(PuzzlePlan data, PuzzleAtmosphere atmosphere, string path)
        {
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            var palette = PuzzlePalette.For(atmosphere);
            try
            {
                var board = root.AddComponent<PuzzleBoard>();
                board.Atmosphere = atmosphere;
                board.StartHints = new GameObject("Start Room Hints");
                board.StartHints.transform.SetParent(root.transform, false);
                board.Rooms = new RoomView[data.Rooms.Length];
                var shadow = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Authored/Shape 1.asset");
                var marker = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Authored/Shape.asset");
                if (!shadow || !marker) throw new InvalidOperationException("Missing shadow or marker sprite");
                for (int i = 0; i < data.Rooms.Length; i++)
                {
                    Vector2 center = data.Rooms[i];
                    Vector2 size = Vector2.one * PuzzlePlan.RoomSize;
                    var view = Instance("Room", root.transform).GetComponent<RoomView>();
                    view.name = "Room " + (i + 1);
                    view.transform.position = center;
                    view.Size = size;
                    view.SpawnPoint.localPosition = Vector3.zero;
                    var floor = view.transform.Find("Floor");
                    floor.localScale = new Vector3(size.x, size.y, 1);
                    floor.GetComponent<SpriteRenderer>().color = palette.RoomColor(new Color(.98f, .95f, .86f));
                    board.Rooms[i] = view;
                    Shape("Room shadow", shadow, -1, root.transform, center + new Vector2(.04f, -.07f),
                        size + Vector2.one * .22f, palette.Shadow);
                    Shape("Start room marker", marker, 1, board.StartHints.transform, center, Vector2.one * .08f, palette.SelectionMarker);
                    float x = center.x, y = center.y, w = size.x / 2, h = size.y / 2;
                    Wall(data, palette.Wall, i, root.transform, true, x - w, y - h, y + h);
                    Wall(data, palette.Wall, i, root.transform, true, x + w, y - h, y + h);
                    Wall(data, palette.Wall, i, root.transform, false, y - h, x - w, x + w);
                    Wall(data, palette.Wall, i, root.transform, false, y + h, x - w, x + w);
                }
                // Все комнаты уже созданы. Теперь номера из плана можно заменить ссылками на RoomView.
                board.Doors = new DoorView[data.Doors.Length];
                for (int i = 0; i < data.Doors.Length; i++)
                {
                    var door = data.Doors[i];
                    var view = Instance("Door", root.transform).GetComponent<DoorView>();
                    view.name = (door.IsExit ? "EXIT " : "Door ") + i;
                    view.transform.position = door.Position;
                    view.RoomA = board.Rooms[door.RoomA];
                    view.RoomB = door.IsExit ? null : board.Rooms[door.RoomB];
                    view.IsExit = door.IsExit;
                    view.Direction = door.Direction;
                    view.Vertical = door.Vertical;
                    view.RefreshAppearance();
                    board.Doors[i] = view;
                }
                board.Player = Instance("Player", root.transform).transform;
                board.Player.gameObject.SetActive(false);
                // Первой в списке стоит стартовая комната контрольного маршрута. Игрок может выбрать другую.
                board.TestStart = board.Rooms[0];
                board.TestRoute = board.Doors; // Двери создаются в порядке прохождения.
                var bounds = new Bounds(board.Rooms[0].Center, Vector3.zero);
                foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true)) bounds.Encapsulate(renderer.bounds);
                // Добавляем место за выходом, чтобы персонаж оставался в кадре до конца хода.
                foreach (var door in board.Doors.Where(d => d.IsExit))
                    bounds.Encapsulate(door.Position + (door.Position - door.RoomA.Center).normalized * .8f);
                board.BoundsCenter = bounds.center;
                board.BoundsSize = (Vector2)bounds.size + Vector2.one * .3f;
                return PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<PuzzleBoard>();
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void Shape(string name, Sprite sprite, int order, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var copy = new GameObject(name).AddComponent<SpriteRenderer>();
            copy.transform.SetParent(parent, false);
            copy.sprite = sprite;
            copy.sortingOrder = order;
            copy.transform.position = position;
            copy.transform.localScale = new Vector3(size.x, size.y, 1);
            copy.color = color;
        }

        // Сортируем проёмы вдоль стены и строим сплошные участки между ними.
        static void Wall(PuzzlePlan data, Color wallColor, int room, Transform parent, bool vertical, float coordinate, float start, float end)
        {
            var openings = data.Doors.Where(d => d.Touches(room) && d.Vertical == vertical &&
                Mathf.Abs((vertical ? d.Position.x : d.Position.y) - coordinate) < .01f)
                .OrderBy(d => vertical ? d.Position.y : d.Position.x);
            // Курсор хранит начало следующего участка стены. После каждой двери переносим его за проём.
            float cursor = start;
            foreach (var door in openings)
            {
                float along = vertical ? door.Position.y : door.Position.x;
                Segment(parent, vertical, coordinate, cursor, Mathf.Max(start, along - DoorView.Width / 2), wallColor);
                cursor = Mathf.Max(cursor, Mathf.Min(end, along + DoorView.Width / 2));
            }
            Segment(parent, vertical, coordinate, cursor, end, wallColor);
        }

        static void Segment(Transform parent, bool vertical, float coordinate, float start, float end, Color color)
        {
            if (end <= start + .01f) return;
            var wall = Instance("Wall", parent).GetComponent<SpriteRenderer>();
            wall.transform.position = vertical ? new Vector2(coordinate, (start + end) / 2) : new Vector2((start + end) / 2, coordinate);
            wall.transform.localScale = vertical ? new Vector3(.085f, end - start + .01f, 1) : new Vector3(end - start + .01f, .085f, 1);
            wall.color = color;
        }
    }
}
