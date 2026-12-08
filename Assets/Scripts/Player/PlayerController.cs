using Game.Infrastructure;
using Game.Input;
using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D), typeof(RigidbodyMotor2D))]
    public sealed class PlayerController : MonoBehaviour
    {
        private enum MovementState { Grounded, Airborne, WallSliding }

        [Header("Ground")]
        [SerializeField, Min(0f)] private float _groundSpeed = 12f;
        [SerializeField, Min(0f)] private float _groundAcceleration = 20f;
        [SerializeField, Min(0f)] private float _groundFriction = 8f;
        [SerializeField, Min(0f)] private float _stopSpeed = 0.02f;

        [Header("Air")]
        [SerializeField, Min(0f)] private float _airSpeed = 8f;
        [SerializeField, Min(0f)] private float _airAcceleration = 10f;
        [SerializeField] private float _gravity = -22f;
        [SerializeField] private float _maxFallSpeed = -12f;

        [Header("Jump")]
        [SerializeField, Min(0f)] private float _jumpHeight = 3.8f;
        [SerializeField, Min(0f)] private float _jumpBuffer = 0.16f;
        [SerializeField, Min(0f)] private float _coyoteTime = 0.12f;
        [SerializeField, Range(0f, 1f)] private float _jumpReleaseMultiplier = 0.5f;

        [Header("Wall Jump")]
        [SerializeField, Min(0f)] private float _wallJumpHeight = 2.6f;
        [SerializeField, Min(0f)] private float _wallJumpNormalForce = 6f;
        [SerializeField, Range(0f, 1f)] private float _wallJumpAccelerationMultiplier = 0.24f;
        [SerializeField, Min(0f)] private float _wallJumpAccelerationTimer = 0.8f;

        [Header("Wall Slide")]
        [SerializeField, Min(0f)] private float _wallSlideGravityMultiplier = 1.2f;
        [SerializeField] private float _wallSlideSpeed = -3.4f;
        [SerializeField] private float _maxWallSlideSpeed = -8f;
        [SerializeField, Min(0f)] private float _wallStickForce = 0.2f;
        [SerializeField, Min(0f)] private float _wallStickTimer = 0.4f;

        [Header("Collision")]
        [SerializeField] private LayerMask _collisionMask = 1;
        [UnityEngine.Serialization.FormerlySerializedAs("_wallProbeDistance")]
        [SerializeField, Min(0f)] private float _wallRayPadding = 0.026f;
        [SerializeField, Min(0f)] private float _wallRayOffset = 0.4f;

        private const float GroundNormalY = 0.65f;
        private const float WallNormalX = 0.65f;
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[8];

        private Rigidbody2D _body;
        private CapsuleCollider2D _capsule;
        private RigidbodyMotor2D _motor;
        private ContactFilter2D _collisionFilter;
        private IInputService _input;
        private Vector2 _move;
        private ButtonState _jump;
        private MovementState _state = MovementState.Airborne;
        private float _coyoteRemaining;
        private float _jumpBufferRemaining;
        private float _wallJumpRemaining;
        private float _wallStickRemaining;
        private bool _skipGroundProbe;
        private bool _jumped;

        internal bool IsStable => _state == MovementState.Grounded;
        internal float GroundSpeed => _groundSpeed;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _capsule = GetComponent<CapsuleCollider2D>();
            _motor = GetComponent<RigidbodyMotor2D>();
            _collisionFilter.SetLayerMask(_collisionMask);
            _collisionFilter.useTriggers = false;
        }

        private void Start() => _input = ServiceLocator.Get<IInputService>();

        private void Update()
        {
            _move = Vector2.ClampMagnitude(_input.Move, 1f);
            ButtonState jump = _input.Jump;
            _jump = new ButtonState(_jump.Pressed || jump.Pressed, jump.Held, _jump.Released || jump.Released);
        }

        private void OnDisable()
        {
            _move = Vector2.zero;
            _jump = default;
            _state = MovementState.Airborne;
            _coyoteRemaining = _jumpBufferRemaining = _wallJumpRemaining = _wallStickRemaining = 0f;
            _skipGroundProbe = _jumped = false;
            _motor.SetGroundContact(false);
        }

        private void FixedUpdate()
        {
            float delta = Time.fixedDeltaTime;
            Vector2 velocity = _body.linearVelocity;
            ButtonState jump = _jump;
            _jump = new ButtonState(false, jump.Held, false);

            _coyoteRemaining = Mathf.Max(0f, _coyoteRemaining - delta);
            _jumpBufferRemaining = Mathf.Max(0f, _jumpBufferRemaining - delta);
            _wallJumpRemaining = Mathf.Max(0f, _wallJumpRemaining - delta);
            _wallStickRemaining = Mathf.Max(0f, _wallStickRemaining - delta);
            if (jump.Pressed)
                _jumpBufferRemaining = _jumpBuffer;

            RigidbodyMotor2D.GroundContact ground = default;
            bool hasSurface = !_skipGroundProbe && !(_jumped && velocity.y > 0f) &&
                _motor.TryGetGround(_collisionFilter, _state == MovementState.Grounded, out ground);
            bool grounded = hasSurface && ground.Normal.y >= GroundNormalY;
            _skipGroundProbe = false;

            if (grounded)
            {
                _jumped = false;
                _coyoteRemaining = 0f;
                _wallJumpRemaining = 0f;
            }
            else if (_state == MovementState.Grounded)
            {
                _coyoteRemaining = _coyoteTime;
            }

            bool wantsJump = jump.Pressed || _jumpBufferRemaining > 0f;
            if (wantsJump && (hasSurface || _coyoteRemaining > 0f))
            {
                Launch(ref velocity, _jumpHeight);
                if (hasSurface && !grounded)
                    velocity = ground.Normal * velocity.y;
            }
            else if (grounded)
            {
                _state = MovementState.Grounded;
            }
            else if (!hasSurface && TryGetWallNormal(out Vector2 wallNormal) &&
                (_state == MovementState.WallSliding || CanStartWallSlide(velocity, wallNormal)))
            {
                _state = MovementState.WallSliding;
                if (wantsJump)
                {
                    velocity.x = Mathf.Sign(wallNormal.x) * _wallJumpNormalForce;
                    _wallJumpRemaining = _wallJumpAccelerationTimer;
                    _wallStickRemaining = 0f;
                    Launch(ref velocity, _wallJumpHeight);
                }
                else
                {
                    ApplyWallSlide(ref velocity, wallNormal, delta);
                }
            }
            else
            {
                _state = MovementState.Airborne;
            }

            if (_state == MovementState.Grounded)
            {
                ApplyGroundMovement(ref velocity, ground, delta);
            }
            else if (_state == MovementState.Airborne)
            {
                ApplyAirMovement(ref velocity, delta);
                if (hasSurface && !_skipGroundProbe)
                    velocity = _motor.ApplySuspension(velocity, ground, delta);
            }

            if (_state != MovementState.Grounded && jump.Released && !jump.Held && velocity.y > 0f && _jumped)
            {
                velocity.y *= _jumpReleaseMultiplier;
                _jumped = false;
            }

            _body.linearVelocity = velocity;
            _motor.SetGroundContact(hasSurface && !_skipGroundProbe);
        }

        private void Launch(ref Vector2 velocity, float height)
        {
            _jumpBufferRemaining = 0f;
            _coyoteRemaining = 0f;
            _jumped = true;
            _skipGroundProbe = true;
            _state = MovementState.Airborne;
            velocity.y = Mathf.Sqrt(2f * Mathf.Abs(_gravity) * height);
        }

        private void ApplyGroundMovement(ref Vector2 velocity, RigidbodyMotor2D.GroundContact ground, float delta)
        {
            Vector2 normal = ground.Normal;
            var tangent = new Vector2(normal.y, -normal.x);
            float speed = Vector2.Dot(velocity, tangent);
            float drop = Mathf.Max(Mathf.Abs(speed), _stopSpeed) * _groundFriction * delta;
            speed = Mathf.MoveTowards(speed, 0f, drop);
            Accelerate(ref speed, _move.x, _groundSpeed, _groundAcceleration, delta);

            velocity = _motor.ApplySuspension(tangent * speed + normal * Vector2.Dot(velocity, normal), ground, delta);
        }

        private void ApplyAirMovement(ref Vector2 velocity, float delta)
        {
            float acceleration = _airAcceleration;
            if (_wallJumpRemaining > 0f && Mathf.Sign(_move.x) != Mathf.Sign(velocity.x))
            {
                float remaining = _wallJumpRemaining / _wallJumpAccelerationTimer;
                acceleration *= Mathf.Lerp(1f, _wallJumpAccelerationMultiplier, remaining);
            }

            velocity.y = Mathf.Max(velocity.y + _gravity * delta, _maxFallSpeed);
            Accelerate(ref velocity.x, _move.x, _airSpeed, acceleration, delta);
        }

        private void ApplyWallSlide(ref Vector2 velocity, Vector2 normal, float delta)
        {
            if (Mathf.Abs(_move.x) <= 0.2f || normal.x * _move.x < 0.5f)
                _wallStickRemaining = _wallStickTimer;

            float slideSpeed = _move.y < -0.2f ? _maxWallSlideSpeed : _wallSlideSpeed;
            velocity.y = Mathf.Max(velocity.y + _gravity * _wallSlideGravityMultiplier * delta, slideSpeed);
            if (_wallStickRemaining == 0f)
                Accelerate(ref velocity.x, _move.x, _airSpeed, _airAcceleration, delta);

            velocity -= normal * (_wallStickForce * delta);
            velocity.y = Mathf.Max(velocity.y, _maxFallSpeed);
        }

        private bool CanStartWallSlide(Vector2 velocity, Vector2 normal)
        {
            return (Mathf.Abs(velocity.x) > 0.2f || Mathf.Abs(_move.x) > 0.2f) &&
                (Mathf.Approximately(_move.x, 0f) || Mathf.Sign(_move.x) == -Mathf.Sign(normal.x));
        }

        private bool TryGetWallNormal(out Vector2 normal)
        {
            bool found = TryProbe(Vector2.left, _wallRayPadding, out RaycastHit2D hit) ||
                TryProbe(Vector2.right, _wallRayPadding, out hit);
            normal = hit.normal;
            return found;
        }

        private bool TryProbe(Vector2 direction, float distance, out RaycastHit2D closestHit)
        {
            closestHit = default;
            float nearest = float.PositiveInfinity;
            for (int ray = -1; ray <= 1; ray++)
            {
                Vector2 origin = GetWallRayOrigin(_capsule, ray);
                int count = gameObject.scene.GetPhysicsScene2D().Raycast(origin, direction,
                    GetWallRayLength(_capsule, distance), _collisionFilter, _hits);
                for (int i = 0; i < count; i++)
                {
                    RaycastHit2D hit = _hits[i];
                    if (hit.collider == null || hit.rigidbody == _body || hit.transform.IsChildOf(transform))
                        continue;

                    bool qualifies = hit.fraction > 0f &&
                        -direction.x * hit.normal.x >= WallNormalX && hit.normal.y < GroundNormalY;
                    if (qualifies && hit.distance < nearest)
                    {
                        nearest = hit.distance;
                        closestHit = hit;
                    }
                }
            }
            return nearest < float.PositiveInfinity;
        }

        private Vector2 GetWallRayOrigin(CapsuleCollider2D capsule, int ray)
        {
            return transform.TransformPoint(capsule.offset + Vector2.up * (ray * _wallRayOffset));
        }

        private float GetWallRayLength(CapsuleCollider2D capsule, float padding)
        {
            return transform.TransformVector(Vector2.right * (capsule.size.x * 0.5f)).magnitude + padding;
        }

        private void OnDrawGizmosSelected()
        {
            if (!TryGetComponent(out CapsuleCollider2D capsule))
                return;

            Gizmos.color = Color.cyan;
            Vector2 reach = Vector2.right * GetWallRayLength(capsule, _wallRayPadding);
            for (int ray = -1; ray <= 1; ray++)
            {
                Vector2 origin = GetWallRayOrigin(capsule, ray);
                Gizmos.DrawLine(origin, origin - reach);
                Gizmos.DrawLine(origin, origin + reach);
            }
        }

        private static void Accelerate(ref float velocity, float input, float speed, float acceleration, float delta)
        {
            if (Mathf.Abs(input) < 0.001f)
                return;

            float remainingSpeed = speed - velocity * input;
            if (remainingSpeed > 0f)
                velocity += input * Mathf.Min(acceleration * speed * delta, remainingSpeed);
        }
    }
}
