using UnityEngine;

namespace Game.Infrastructure
{
    public sealed class BootstrapService : MonoBehaviour, IBootstrapService
    {
        public void Bootstrap() => ServiceLocator.Register<IBootstrapService>(this);

        private void OnDestroy() => ServiceLocator.Unregister<IBootstrapService>(this);
    }
}
