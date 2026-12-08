using UnityEngine;

namespace Game.Infrastructure
{
    public static class Bootstrapper
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (ServiceLocator.TryGet<IBootstrapService>(out _))
                return;

            var prefab = Resources.Load<GameObject>("ServiceRoot");
            if (prefab == null || prefab.GetComponent<IBootstrapService>() == null)
            {
                Debug.LogError("Resources/ServiceRoot needs a BootstrapService component.");
                return;
            }

            GameObject root = Object.Instantiate(prefab);
            root.name = "[Services]";
            Object.DontDestroyOnLoad(root);

            foreach (IBootstrapable service in root.GetComponentsInChildren<IBootstrapable>())
                service.Bootstrap();
        }
    }
}
