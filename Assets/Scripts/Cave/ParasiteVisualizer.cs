using UnityEngine;

namespace Game.Cave
{
    [RequireComponent(typeof(ParasiteManager))]
    public sealed class ParasiteVisualizer : MonoBehaviour
    {
        [SerializeField] private GameObject _nestPrefab;
        [SerializeField] private GameObject _pointPrefab;
        [SerializeField] private LineRenderer _edgePrefab;
        [SerializeField, Min(1)] private int _segmentsPerEdge = 4;

        private ParasiteManager _parasite;
        private Transform _visuals;
        private int _pointCount;
        private int _edgeCount;
        private bool _dirty;

        private void Awake()
        {
            _parasite = GetComponent<ParasiteManager>();
            _visuals = new GameObject("Parasite Visuals").transform;
            _visuals.SetParent(transform, false);
        }

        private void OnEnable()
        {
            _parasite.NestAdded += OnNestAdded;
            _parasite.EdgeAdded += OnEdgeAdded;
            _visuals.gameObject.SetActive(true);
            _dirty = true;
        }

        private void OnDisable()
        {
            _parasite.NestAdded -= OnNestAdded;
            _parasite.EdgeAdded -= OnEdgeAdded;
            _visuals.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_visuals != null)
                Destroy(_visuals.gameObject);
        }

        private void OnNestAdded(ParasitePoint nest) => _dirty = true;
        private void OnEdgeAdded(ParasiteEdge edge) => _dirty = true;

        private void LateUpdate()
        {
            if (!_dirty)
                return;

            _dirty = false;
            var points = _parasite.Points;
            while (_pointCount < points.Count)
            {
                ParasitePoint point = points[_pointCount++];
                if (point.IsNest && _nestPrefab != null)
                    Instantiate(_nestPrefab, point.Position, _nestPrefab.transform.rotation, _visuals);
            }

            var edges = _parasite.Edges;
            while (_edgeCount < edges.Count)
            {
                ParasiteEdge edge = edges[_edgeCount++];
                SpawnGrowth(points[edge.ParentIndex].Position, points[edge.ChildIndex].Position);
            }
        }

        private void SpawnGrowth(Vector2 start, Vector2 end)
        {
            ParasitePointAnimator pointAnimator = null;
            if (_pointPrefab != null)
            {
                GameObject point = Instantiate(_pointPrefab, end, _pointPrefab.transform.rotation, _visuals);
                if (point.TryGetComponent(out ParasitePointAnimator animator) && animator.isActiveAndEnabled)
                {
                    pointAnimator = animator;
                    pointAnimator.Prepare();
                }
            }

            if (_edgePrefab != null)
            {
                LineRenderer line = Instantiate(_edgePrefab, _visuals);
                if (line.TryGetComponent(out ParasiteEdgeCollider edgeCollider))
                    edgeCollider.Generate(start, end);

                if (line.TryGetComponent(out ParasiteEdgeAnimator animator) && animator.isActiveAndEnabled)
                {
                    animator.StartAnimation(start, end, _segmentsPerEdge,
                        pointAnimator != null ? pointAnimator.StartAnimation : null);
                    return;
                }

                ParasiteEdgeAnimator.SetLine(line, start, end, _segmentsPerEdge);
            }

            pointAnimator?.StartAnimation();
        }
    }
}
