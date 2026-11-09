using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorPuzzle.EditorGeneration
{
    // Converts generated data into the same saved components the existing game uses.
    internal static class PuzzlePrefabBaker
    {
        const string Templates = "Assets/Prefabs/Authored/";

        static GameObject Instance(string name, Transform parent)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Templates + name + ".prefab");
            if (!asset) throw new InvalidOperationException("Missing template: " + name);
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            copy.transform.SetParent(parent, false);
            return copy;
        }

        public static PuzzleBoard Bake(LevelDefinition data, PuzzleAtmosphere atmosphere, string path)
        {
            if (!PuzzleSolver.TryFindWinningRoute(data, out int start, out int[] route))
                throw new InvalidOperationException("No winning route: " + data.Name);
            var root = new GameObject(data.Name);
            try
            {
                var board = root.AddComponent<PuzzleBoard>();
                board.Atmosphere = atmosphere;
                board.StartHints = new GameObject("Start Room Hints");
                board.StartHints.transform.SetParent(root.transform, false);
                board.Rooms = new RoomView[data.Rooms.Length];
                var sample = AssetDatabase.LoadAssetAtPath<PuzzleBoard>(Templates + "L1P1.prefab");
                var renderers = sample.GetComponentsInChildren<SpriteRenderer>(true);
                var shadow = renderers.First(r => r.name == "Room shadow");
                var marker = renderers.First(r => r.name == "Start room marker");
                for (int i = 0; i < data.Rooms.Length; i++)
                {
                    var room = data.Rooms[i];
                    var view = Instance("Room", root.transform).GetComponent<RoomView>();
                    view.name = "Room " + (i + 1);
                    view.transform.position = room.Center;
                    view.Size = room.Size;
                    view.SpawnPoint.localPosition = room.SpawnPoint - room.Center;
                    var floor = view.transform.Find("Floor");
                    floor.localScale = new Vector3(room.Size.x, room.Size.y, 1);
                    floor.GetComponent<SpriteRenderer>().color = data.Palette.RoomColor(data.FloorColor);
                    board.Rooms[i] = view;
                    CopyShape(shadow, root.transform, room.Center + new Vector2(.04f, -.07f),
                        room.Size + Vector2.one * .22f, data.Palette.Shadow);
                    CopyShape(marker, board.StartHints.transform, room.Center, Vector2.one * .08f, data.Palette.SelectionMarker);
                    float x = room.Center.x, y = room.Center.y, w = room.Size.x / 2, h = room.Size.y / 2;
                    Wall(data, i, root.transform, true, x - w, y - h, y + h);
                    Wall(data, i, root.transform, true, x + w, y - h, y + h);
                    Wall(data, i, root.transform, false, y - h, x - w, x + w);
                    Wall(data, i, root.transform, false, y + h, x - w, x + w);
                }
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
                board.TestStart = board.Rooms[start];
                board.TestRoute = route.Select(i => board.Doors[i]).ToArray();
                var bounds = new Bounds(board.Rooms[0].Center, Vector3.zero);
                foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true)) bounds.Encapsulate(renderer.bounds);
                foreach (var door in board.Doors.Where(d => d.IsExit))
                    bounds.Encapsulate(door.Position + (door.Position - door.RoomA.Center).normalized * .8f);
                board.BoundsCenter = bounds.center;
                board.BoundsSize = (Vector2)bounds.size + Vector2.one * .3f;
                return PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<PuzzleBoard>();
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void CopyShape(SpriteRenderer sample, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var copy = Object.Instantiate(sample.gameObject, parent).GetComponent<SpriteRenderer>();
            copy.name = sample.name;
            copy.transform.position = position;
            copy.transform.localScale = new Vector3(size.x, size.y, 1);
            copy.color = color;
        }

        static void Wall(LevelDefinition data, int room, Transform parent, bool vertical, float coordinate, float start, float end)
        {
            var openings = data.Doors.Where(d => d.Touches(room) && d.Vertical == vertical &&
                Mathf.Abs((vertical ? d.Position.x : d.Position.y) - coordinate) < .01f)
                .OrderBy(d => vertical ? d.Position.y : d.Position.x);
            float cursor = start;
            foreach (var door in openings)
            {
                float along = vertical ? door.Position.y : door.Position.x;
                Segment(parent, vertical, coordinate, cursor, Mathf.Max(start, along - DoorView.Width / 2), data.Palette.Wall);
                cursor = Mathf.Max(cursor, Mathf.Min(end, along + DoorView.Width / 2));
            }
            Segment(parent, vertical, coordinate, cursor, end, data.Palette.Wall);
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
