using UnityEngine;

// A room is authored in Prefab Mode. SpawnPoint is the pawn's resting position.
public sealed class RoomView : MonoBehaviour
{
    public Vector2 Size = new Vector2(1.8f, 1.8f);
    public Transform SpawnPoint;
    public Vector2 Center => transform.position;
    private void OnValidate()
    {
        Transform floor = transform.Find("Floor");
        if (floor) floor.localScale = new Vector3(Size.x, Size.y, 1);
    }
    public bool Contains(Vector2 point)
    {
        Vector2 offset = point - Center;
        return Mathf.Abs(offset.x) < Size.x * 0.5f && Mathf.Abs(offset.y) < Size.y * 0.5f;
    }
}
