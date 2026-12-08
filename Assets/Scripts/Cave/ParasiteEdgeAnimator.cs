using System;
using LitMotion;
using UnityEngine;

namespace Game.Cave
{
    [RequireComponent(typeof(LineRenderer))]
    public sealed class ParasiteEdgeAnimator : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _stretchDuration = 0.2f;

        private LineRenderer _line;
        private Vector2 _start;
        private Vector2 _end;
        private Action _onComplete;
        private MotionHandle _motion;
        private bool _started;

        private void Awake() => _line = GetComponent<LineRenderer>();

        public void StartAnimation(Vector2 start, Vector2 end, int segments, Action onComplete)
        {
            _motion.TryCancel();
            _start = start;
            _end = end;
            _onComplete = onComplete;
            _started = true;
            SetLine(_line, start, start, segments);

            if (_stretchDuration <= 0f)
            {
                Complete();
                return;
            }

            _motion = LMotion.Create(0f, 1f, _stretchDuration)
                .WithScheduler(MotionScheduler.Update)
                .WithOnComplete(Complete)
                .Bind(progress => SetVertices(_line, _start, Vector2.Lerp(_start, _end, progress)));
        }

        internal static void SetLine(LineRenderer line, Vector2 start, Vector2 end, int segments)
        {
            line.useWorldSpace = true;
            line.loop = false;
            line.positionCount = Mathf.Max(1, segments) + 1;
            SetVertices(line, start, end);
        }

        private static void SetVertices(LineRenderer line, Vector2 start, Vector2 end)
        {
            int segments = line.positionCount - 1;
            line.SetPosition(0, start);
            for (int i = 1; i < segments; i++)
                line.SetPosition(i, Vector2.Lerp(start, end, (float)i / segments));
            line.SetPosition(segments, end);
        }

        private void Complete()
        {
            SetVertices(_line, _start, _end);
            Action onComplete = _onComplete;
            _onComplete = null;
            onComplete?.Invoke();
        }

        private void OnDisable()
        {
            _motion.TryCancel();
            _onComplete = null;
            if (_started)
                SetVertices(_line, _start, _end);
        }
    }
}
