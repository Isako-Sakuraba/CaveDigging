using Game.Infrastructure;
using Game.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    [RequireComponent(typeof(CapsuleCollider2D))]
    public sealed class GlowstickThrower : MonoBehaviour
    {
        [SerializeField] private Glowstick _glowstickPrefab;
        [SerializeField, Min(0f)] private float _throwSpeed = 10f;
        [SerializeField, Min(0f)] private float _cooldownDuration = 1f;

        private IInputService _input;
        private CapsuleCollider2D _capsule;
        private double _readyAt;

        public float RemainingCooldown => Mathf.Max(0f, (float)(_readyAt - Time.timeAsDouble));

        public float Progress => _cooldownDuration <= 0f
            ? 1f
            : Mathf.Clamp01(1f - RemainingCooldown / _cooldownDuration);

        private void Awake() => _capsule = GetComponent<CapsuleCollider2D>();

        private void Start() => _input = ServiceLocator.Get<IInputService>();

        private void Update()
        {
            if (!_input.Glowstick.Pressed || RemainingCooldown > 0f || !_glowstickPrefab)
                return;

            Mouse mouse = Mouse.current;
            Camera camera = Camera.main;
            if (mouse == null || !camera)
                return;

            Vector3 origin = transform.TransformPoint(_capsule.offset);
            Plane gameplayPlane = new Plane(Vector3.forward, origin);
            Ray mouseRay = camera.ScreenPointToRay(mouse.position.ReadValue());
            if (!gameplayPlane.Raycast(mouseRay, out float distance))
                return;

            Vector2 direction = ((Vector2)(mouseRay.GetPoint(distance) - origin)).normalized;
            if (direction == Vector2.zero)
                return;

            Glowstick glowstick = Instantiate(_glowstickPrefab, origin, Quaternion.identity);
            Physics2D.IgnoreCollision(_capsule, glowstick.GetComponent<Collider2D>());
            glowstick.Launch(direction * _throwSpeed);
            _readyAt = Time.timeAsDouble + _cooldownDuration;
        }
    }
}
