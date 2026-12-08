using LitMotion;
using UnityEngine;

namespace Game.Cave
{
    public sealed class ParasitePointAnimator : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _startDelay = 0.05f;
        [SerializeField, Min(0f)] private float _popDuration = 0.15f;

        private Vector3 _authoredScale;
        private MotionHandle _motion;

        private void Awake() => _authoredScale = transform.localScale;

        public void Prepare()
        {
            _motion.TryCancel();
            transform.localScale = Vector3.zero;
        }

        public void StartAnimation()
        {
            if (!isActiveAndEnabled)
                return;

            Prepare();
            if (_startDelay <= 0f && _popDuration <= 0f)
            {
                transform.localScale = _authoredScale;
                return;
            }

            _motion = LMotion.Create(0f, 1f, Mathf.Max(0f, _popDuration))
                .WithDelay(Mathf.Max(0f, _startDelay))
                .WithEase(Ease.OutCubic)
                .WithScheduler(MotionScheduler.Update)
                .Bind(scale => transform.localScale = _authoredScale * scale);
        }

        private void OnDisable()
        {
            _motion.TryCancel();
            transform.localScale = _authoredScale;
        }
    }
}
