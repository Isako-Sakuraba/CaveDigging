using UnityEngine;

namespace Game.Cave
{
    [CreateAssetMenu(fileName = "CaveMaterialPreset", menuName = "Cave/Material Preset")]
    public sealed class MaterialPreset : ScriptableObject
    {
        [SerializeField] private Material _stone;
        [SerializeField] private Material _bedrock;
        [SerializeField] private Material _gold;
        [SerializeField] private Material _ruby;

        public Material GetMaterial(CaveMaterial material)
        {
            return material switch
            {
                CaveMaterial.Stone => _stone,
                CaveMaterial.Bedrock => _bedrock,
                CaveMaterial.Gold => _gold,
                CaveMaterial.Ruby => _ruby,
                _ => null
            };
        }
    }
}
