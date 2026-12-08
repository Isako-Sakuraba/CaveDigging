using System;
using UnityEngine;

namespace Game.Player
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public sealed class RigidbodyMotor2D : MonoBehaviour
    {
        private const float MinimumSuspensionNormalY = 0.2f;

        [SerializeField, Min(0f)] private float _rideClearance = 0.08f;
        [SerializeField, Min(0f)] private float _groundCheckDistance = 0.12f;
        [SerializeField, Min(0f)] private float _snapDistance = 0.4f;
        [SerializeField, Min(0f)] private float _spring = 900f;
        [SerializeField, Min(0f)] private float _damping = 60f;

        public event Action Landed;
        public event Action LostGround;

        internal bool HasGround => _hasGround;

        private bool _hasGround;
        private Rigidbody2D _body;
        private CapsuleCollider2D _capsule;
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[8];

        internal readonly struct GroundContact
        {
            public readonly Vector2 Normal;
            public readonly float HeightError;

            public GroundContact(Vector2 normal, float heightError)
            {
                Normal = normal;
                HeightError = heightError;
            }
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _capsule = GetComponent<CapsuleCollider2D>();
        }

        internal bool TryGetGround(ContactFilter2D filter, bool wasGrounded, out GroundContact ground)
        {
            ground = default;
            Vector2 origin = _body.position + (Vector2)transform.TransformVector(_capsule.offset);
            float halfHeight = _capsule.bounds.extents.y;
            float radius = _capsule.bounds.extents.x;
            // A vertical ray needs extra reach before the rounded capsule touches a slope.
            float maxSlopeClearance = radius * (1f / MinimumSuspensionNormalY - 1f);
            float reach = halfHeight + _rideClearance + _groundCheckDistance + (wasGrounded ? _snapDistance : 0f);
            int count = gameObject.scene.GetPhysicsScene2D().Raycast(origin, Vector2.down, reach + maxSlopeClearance, filter, _hits);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = _hits[i];
                if (hit.rigidbody == _body || hit.fraction == 0f || hit.normal.y < MinimumSuspensionNormalY)
                    continue;

                float slopeClearance = radius * (1f / hit.normal.y - 1f);
                if (hit.distance > reach + slopeClearance)
                    continue;

                ground = new GroundContact(hit.normal, halfHeight + _rideClearance + slopeClearance - hit.distance);
                return true;
            }
            return false;
        }

        internal void SetGroundContact(bool hasGround)
        {
            if (_hasGround == hasGround)
                return;

            _hasGround = hasGround;
            if (hasGround)
                Landed?.Invoke();
            else
                LostGround?.Invoke();
        }

        internal Vector2 ApplySuspension(Vector2 velocity, GroundContact ground, float delta)
        {
            float separationSpeed = Vector2.Dot(velocity, ground.Normal);
            float dampingAtNextTick = _damping + _spring * delta;
            float correction = (_spring * ground.HeightError * ground.Normal.y - dampingAtNextTick * separationSpeed) /
                (1f + dampingAtNextTick * delta);
            return velocity + ground.Normal * (correction * delta);
        }
    }
}
