using UnityEngine;

namespace Game.Cave
{
    public sealed class NestSpawner : MonoBehaviour
    {
        [SerializeField] private ParasiteManager _parasite;

        private void Start()
        {
            if (_parasite != null)
                _parasite.TryAddNest(transform.position);
        }
    }
}
