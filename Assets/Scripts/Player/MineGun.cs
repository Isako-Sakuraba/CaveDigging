using System;
using Game.Cave;
using Game.Infrastructure;
using Game.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    [DefaultExecutionOrder(100)]
    public sealed class MineGun : MonoBehaviour
    {
        private enum State { Idle, Charging, Shot }

        [SerializeField] private Transform _rayOrigin;
        [SerializeField] private LayerMask _caveMask;
        [SerializeField, Min(0.1f)] private float _range = 12f;
        [SerializeField, Min(0.1f)] private float _radius = 3f;
        [SerializeField, Min(0.01f)] private float _miningSpeed = 2.44949f;
        [SerializeField, Min(0f)] private float _miningDurationMin = 0.32f;
        [SerializeField, Range(0f, 0.95f)] private float _distanceMultiplier = 0.5f;
        [SerializeField, Min(0f)] private float _cooldown = 0.15f;
        [SerializeField, Min(0f)] private float _brokenChargeCooldown = 0.5f;

        private IInputService _input;
        private CaveVisualizer _cave;
        private CaveChunkManager _chunks;
        private State _state;
        private Vector3 _target;
        private float _until;
        private float _chargeDuration;

        public bool IsCharging => _state == State.Charging;
        public bool IsInCooldown => _state == State.Shot;
        public bool IsInBrokenCooldown { get; private set; }
        public Vector3 LockedTarget => _target;
        internal Vector3 MuzzlePosition => _rayOrigin.position;
        public float ChargeProgress => IsCharging
            ? (_chargeDuration > 0f ? Mathf.Clamp01(1f - (_until - Time.time) / _chargeDuration) : 1f)
            : 0f;

        public event Action ChargeStarted;
        public event Action Fired;
        public event Action CooldownFinished;
        public event Action ChargeInterrupted;

        private void Awake()
        {
            if (!_rayOrigin)
                throw new InvalidOperationException("MineGun requires a ray origin.");
        }

        private void Start()
        {
            _input = ServiceLocator.Get<IInputService>();
            _cave = ServiceLocator.Get<CaveVisualizer>();
            _chunks = ServiceLocator.Get<CaveChunkManager>();
        }

        private void LateUpdate()
        {
            switch (_state)
            {
                case State.Idle:
                    if (_input.Primary.Held && TryLock())
                        BeginCharge();
                    break;

                case State.Charging:
                    if (((Vector2)(_target - MuzzlePosition)).sqrMagnitude > _range * _range)
                    {
                        IsInBrokenCooldown = true;
                        BeginCooldown(Mathf.Max(_cooldown, _brokenChargeCooldown));
                        ChargeInterrupted?.Invoke();
                    }
                    else if (!_input.Primary.Held)
                    {
                        ResetShot();
                        ChargeInterrupted?.Invoke();
                    }
                    else if (Time.time >= _until)
                    {
                        Carve();
                        BeginCooldown(_cooldown);
                        Fired?.Invoke();
                    }
                    break;

                case State.Shot:
                    if (Time.time >= _until)
                    {
                        ResetShot();
                        CooldownFinished?.Invoke();
                    }
                    break;
            }
        }

        private void OnDisable() => ResetShot();

        private void BeginCharge()
        {
            float distance = ((Vector2)(_target - MuzzlePosition)).magnitude;
            _chargeDuration = Mathf.Max(_miningDurationMin, Mathf.Pow(distance, 1f - _distanceMultiplier) / _miningSpeed);
            _state = State.Charging;
            _until = Time.time + _chargeDuration;
            ChargeStarted?.Invoke();
        }

        private void BeginCooldown(float duration)
        {
            _state = State.Shot;
            _until = Time.time + duration;
        }

        private void ResetShot()
        {
            _state = State.Idle;
            IsInBrokenCooldown = false;
        }

        private bool TryLock()
        {
            Camera camera = Camera.main;
            Mouse mouse = Mouse.current;
            if (!camera || mouse == null)
                throw new InvalidOperationException("MineGun aiming requires a main camera and mouse.");

            Vector3 origin = MuzzlePosition;
            Ray ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            if (!new Plane(Vector3.forward, origin).Raycast(ray, out float distance))
                return false;

            Vector2 direction = ((Vector2)(ray.GetPoint(distance) - origin)).normalized;
            if (direction == Vector2.zero)
                return false;

            RaycastHit2D hit = Physics2D.Raycast(origin, direction, _range, _caveMask);
            if (!hit.collider)
                return false;

            _target = new Vector3(hit.point.x, hit.point.y, origin.z);
            return true;
        }

        private void Carve()
        {
            float threshold = _cave.AirThreshold;
            if (threshold <= 0f)
                return;

            Vector2 center = _cave.WorldToGrid(_target);
            int minX = Mathf.Max(0, Mathf.FloorToInt(center.x - _radius));
            int minY = Mathf.Max(0, Mathf.FloorToInt(center.y - _radius));
            int maxX = Mathf.Min(_chunks.SourceWidth - 1, Mathf.CeilToInt(center.x + _radius));
            int maxY = Mathf.Min(_chunks.SourceHeight - 1, Mathf.CeilToInt(center.y + _radius));

            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float depth = 1f - Vector2.Distance(center, new Vector2(x, y)) / _radius;
                if (depth <= 0f)
                    continue;

                CavePoint point = _chunks[x, y];
                point.Density = Mathf.Min(point.Density, threshold * (1f - 0.5f * depth));
                _chunks[x, y] = point;
            }
        }
    }
}
