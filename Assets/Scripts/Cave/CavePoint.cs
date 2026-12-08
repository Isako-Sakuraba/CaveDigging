using System;

namespace Game.Cave
{
    [Serializable]
    public struct CavePoint
    {
        public CaveMaterial Material { get; set; }

        private float _density;
        public float Density
        {
            get => _density;
            set => _density = UnityEngine.Mathf.Clamp01(value);
        }

        public CavePoint(CaveMaterial material, float density)
        {
            Material = material;
            _density = UnityEngine.Mathf.Clamp01(density);
        }
    }
}
