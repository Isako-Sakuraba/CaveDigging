using UnityEngine;

namespace Game.Cave
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CapsuleCollider2D))]
    public sealed class ParasiteEdgeCollider : MonoBehaviour
    {
        public void Generate(Vector2 start, Vector2 end)
        {
            var capsule = GetComponent<CapsuleCollider2D>();
            float diameter = capsule.direction == CapsuleDirection2D.Horizontal
                ? capsule.size.y
                : capsule.size.x;

            Vector2 edge = end - start;
            float angle = Mathf.Atan2(edge.y, edge.x) * Mathf.Rad2Deg;
            transform.SetPositionAndRotation((start + end) * 0.5f, Quaternion.Euler(0f, 0f, angle));

            float length = transform.InverseTransformVector(edge).magnitude;
            capsule.direction = CapsuleDirection2D.Horizontal;
            capsule.offset = Vector2.zero;
            capsule.size = new Vector2(length + diameter, diameter);
        }
    }
}
