using LitMotion;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Player
{
    [DefaultExecutionOrder(110)]
    [RequireComponent(typeof(MineGun))]
    public sealed class MineGunView : MonoBehaviour
    {
        [SerializeField] private Transform _muzzle;
        [SerializeField] private LineRenderer _line;
        [SerializeField] private Transform _progressIndicator;
        [SerializeField] private ParticleSystem _carveEffect;
        [SerializeField] private Light2D _beamLight;
        [SerializeField, Min(0.01f)] private float _lightPadding = 0.18f;
        [SerializeField, Range(2, 32)] private int _lightCapSegments = 8;
        [SerializeField] private Color _normalColor = new Color(0.18f, 0.53f, 1f);
        [SerializeField] private Color _brokenColor = new Color(1f, 0.24f, 0.2f);
        [SerializeField, Min(0f)] private float _brokenColorTransitionDuration = 0.045f;
        [SerializeField, Min(0f)] private float _extendDuration = 0.12f;
        [SerializeField, Min(0f)] private float _snapDuration = 0.08f;

        private MineGun _gun;
        private MotionHandle _beamMotion;
        private MotionHandle _colorMotion;
        private SpriteRenderer _indicatorRenderer;
        private Vector3 _beamTarget;
        private float _beamExtension;
        private Vector3[] _lightPath;

        private void Awake()
        {
            _gun = GetComponent<MineGun>();
            _indicatorRenderer = _progressIndicator.GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            _gun.ChargeStarted += StartCharge;
            _gun.ChargeInterrupted += InterruptCharge;
            _gun.CooldownFinished += RestoreNormalColor;
            _gun.Fired += PlayCarveEffect;
            SetColor(_gun.IsInBrokenCooldown ? _brokenColor : _normalColor);
            if (_gun.IsCharging)
                StartCharge();
            else
                HideCharge();
        }

        private void OnDisable()
        {
            _gun.ChargeStarted -= StartCharge;
            _gun.ChargeInterrupted -= InterruptCharge;
            _gun.CooldownFinished -= RestoreNormalColor;
            _gun.Fired -= PlayCarveEffect;
            _beamMotion.TryCancel();
            RestoreNormalColor();
            HideCharge();
        }

        private void LateUpdate()
        {
            if (!_gun.isActiveAndEnabled)
            {
                _beamMotion.TryCancel();
                RestoreNormalColor();
                HideCharge();
                return;
            }

            if (_line.enabled)
                DrawBeam();

            if (_gun.IsCharging)
                UpdateIndicator();
        }

        private void OnDestroy()
        {
            _beamMotion.TryCancel();
            _colorMotion.TryCancel();
        }

        private void StartCharge()
        {
            _beamMotion.TryCancel();
            RestoreNormalColor();
            _beamTarget = _gun.LockedTarget;
            _beamExtension = 0f;
            DrawBeam();
            _line.enabled = true;
            UpdateIndicator();
            _progressIndicator.gameObject.SetActive(true);
            _beamMotion = LMotion.Create(0f, 1f, _extendDuration)
                .WithEase(Ease.OutExpo)
                .Bind(SetBeamExtension);
        }

        private void SetBeamExtension(float extension)
        {
            _beamExtension = extension;
            DrawBeam();
        }

        private void DrawBeam()
        {
            Vector3 start = _muzzle.position;
            Vector3 end = Vector3.Lerp(start, _beamTarget, _beamExtension);
            end.z = start.z;
            _line.SetPosition(0, start);
            _line.SetPosition(1, end);
            DrawBeamLight(start, end);
        }

        private void DrawBeamLight(Vector2 start, Vector2 end)
        {
            if (!_beamLight)
                return;

            Vector2 direction = (end - start).normalized;
            _beamLight.enabled = direction != Vector2.zero;
            if (!_beamLight.enabled)
                return;

            int segments = _lightCapSegments;
            int pointsPerCap = segments + 1;
            if (_lightPath == null || _lightPath.Length != pointsPerCap * 2)
                _lightPath = new Vector3[pointsPerCap * 2];

            Vector2 across = Vector2.Perpendicular(direction);
            Transform lightTransform = _beamLight.transform;
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.PI * (i / (float)segments - 0.5f);
                Vector2 offset = _lightPadding * (direction * Mathf.Cos(angle) + across * Mathf.Sin(angle));
                _lightPath[i] = (Vector2)lightTransform.InverseTransformPoint(end + offset);
                _lightPath[i + pointsPerCap] = (Vector2)lightTransform.InverseTransformPoint(start - offset);
            }
            _beamLight.SetShapePath(_lightPath);
        }

        private void UpdateIndicator()
        {
            Vector3 start = _muzzle.position;
            Vector2 direction = _beamTarget - start;
            Vector3 indicatorPosition = Vector3.Lerp(start, _beamTarget, _gun.ChargeProgress);
            indicatorPosition.z = start.z;
            _progressIndicator.SetPositionAndRotation(
                indicatorPosition,
                Quaternion.AngleAxis(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, Vector3.forward));
        }

        private void InterruptCharge()
        {
            if (_gun.IsInBrokenCooldown)
            {
                _colorMotion.TryCancel();
                _colorMotion = LMotion.Create(_line.startColor, _brokenColor, _brokenColorTransitionDuration)
                    .Bind(SetColor);
            }
            SnapBeam();
        }

        private void RestoreNormalColor()
        {
            _colorMotion.TryCancel();
            SetColor(_normalColor);
        }

        private void SetColor(Color color)
        {
            _line.startColor = color;
            _line.endColor = color;
            if (_beamLight)
                _beamLight.color = color;
            if (_indicatorRenderer)
                _indicatorRenderer.color = color;
        }

        private void SnapBeam()
        {
            _progressIndicator.gameObject.SetActive(false);
            _beamMotion.TryCancel();
            _beamMotion = LMotion.Create(_beamExtension, 0f, _snapDuration)
                .WithEase(Ease.InExpo)
                .WithOnComplete(HideCharge)
                .Bind(SetBeamExtension);
        }

        private void HideCharge()
        {
            _line.enabled = false;
            if (_beamLight)
                _beamLight.enabled = false;
            _progressIndicator.gameObject.SetActive(false);
        }

        private void PlayCarveEffect()
        {
            SnapBeam();
            _carveEffect.transform.position = _gun.LockedTarget;
            _carveEffect.Play();
        }
    }
}
