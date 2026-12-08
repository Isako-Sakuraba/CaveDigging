using UnityEngine;

namespace Game.Cave
{
    public static class PlayerSpawnFinder
    {
        private const float Clearance = 0.03f;

        public static bool TryFind(CaveGenerator cave, CaveVisualizer view, CapsuleCollider2D capsule,
            float step, float dropHeight, out Vector3 floor, out Vector3 playerRoot)
        {
            Vector2 scale = capsule.transform.lossyScale;
            Vector2 size = Vector2.Scale(capsule.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
            Vector2 offset = Vector2.Scale(capsule.offset, scale);
            Vector2 gridX = view.GridToWorld(Vector2.right) - view.GridToWorld(Vector2.zero);
            Vector2 gridY = view.GridToWorld(Vector2.up) - view.GridToWorld(Vector2.zero);
            var mask = new ContactFilter2D { useTriggers = false };
            mask.SetLayerMask(1 << view.gameObject.layer);
            var hits = new RaycastHit2D[1];
            var overlaps = new Collider2D[1];

            bool Search(float strideX, float strideY, float probeDepth, out Vector3 landing, out Vector3 root)
            {
                for (float y = cave.Height - 2; y >= 1; y -= strideY)
                for (float x = 1; x <= cave.Width - 2; x += strideX)
                {
                    Vector3 sample = view.GridToWorld(new Vector2(x, y));
                    if (Physics2D.Raycast(sample, Vector2.down, mask, hits, probeDepth) == 0 ||
                        hits[0].fraction <= 0f || hits[0].normal.y < 0.65f)
                        continue;

                    Vector2 foot = hits[0].point;
                    Vector2 center = foot + Vector2.up * (size.y * 0.5f + Clearance);
                    Vector2 drop = center + Vector2.up * dropHeight;
                    Vector2 min = view.WorldToGrid(center - size * 0.5f);
                    Vector2 max = view.WorldToGrid(drop + size * 0.5f);
                    if (min.x < 0 || min.y < 0 || max.x > cave.Width - 1 || max.y > cave.Height - 1)
                        continue;

                    if (Physics2D.OverlapCapsule(center, size, capsule.direction, 0, mask, overlaps) != 0 ||
                        Physics2D.CapsuleCast(center, size, capsule.direction, 0, Vector2.up,
                            mask, hits, dropHeight) != 0)
                        continue;

                    landing = new Vector3(foot.x, foot.y, sample.z);
                    root = new Vector3(drop.x - offset.x, drop.y - offset.y, sample.z);
                    return true;
                }

                landing = root = default;
                return false;
            }

            return Search(step / gridX.magnitude, step / gridY.magnitude, step, out floor, out playerRoot) ||
                   Search(1, 1, gridY.magnitude, out floor, out playerRoot);
        }
    }
}
