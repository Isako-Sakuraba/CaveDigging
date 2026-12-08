using UnityEngine;

namespace Game.Cave
{
    public sealed class CaveBackground : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private VoronoiSettings _settings;
        [SerializeField, Min(0f)] private float _margin = 2f;

        private Sprite _generatedSprite;
        private Texture2D _generatedTexture;

        internal void Initialize(Transform parent, int width, int height, int seed)
        {
            if (_generatedSprite != null || _spriteRenderer == null || _settings == null)
                return;

            _generatedTexture = VoronoiGenerator.GenerateTileable(_settings, seed);
            var rect = new Rect(0, 0, _generatedTexture.width, _generatedTexture.height);
            _generatedSprite = Sprite.Create(_generatedTexture, rect, new Vector2(.5f, .5f), 64f, 0, SpriteMeshType.FullRect);

            // Mesh cells span the intervals between samples, from zero to width/height minus one.
            var caveSize = new Vector2(width - 1, height - 1);
            Transform spriteTransform = _spriteRenderer.transform;
            spriteTransform.SetParent(parent, false);
            spriteTransform.localPosition = new Vector3(caveSize.x * .5f, caveSize.y * .5f, 1f);
            spriteTransform.localRotation = Quaternion.identity;
            spriteTransform.localScale = Vector3.one;

            _spriteRenderer.sprite = _generatedSprite;
            _spriteRenderer.drawMode = SpriteDrawMode.Tiled;
            _spriteRenderer.tileMode = SpriteTileMode.Continuous;
            _spriteRenderer.size = caveSize + Vector2.one * (2f * _margin);
        }

        private void OnDestroy()
        {
            if (_spriteRenderer != null && _spriteRenderer.sprite == _generatedSprite)
                _spriteRenderer.sprite = null;
            if (_generatedSprite != null)
                Destroy(_generatedSprite);
            if (_generatedTexture != null)
                Destroy(_generatedTexture);
        }
    }
}
