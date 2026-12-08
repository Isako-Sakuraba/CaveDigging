using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Infrastructure
{
    public static class ServiceLocator
    {
        private static readonly Dictionary<Type, object> Services = new Dictionary<Type, object>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Services.Clear();

        public static void Register<T>(T service) where T : class
        {
            if (service == null)
                throw new ArgumentNullException(nameof(service));

            if (TryGet<T>(out var existing) && !ReferenceEquals(existing, service))
                throw new InvalidOperationException($"A service for {typeof(T).Name} is already registered.");

            Services[typeof(T)] = service;
        }

        public static T Get<T>() where T : class
        {
            if (TryGet<T>(out var service))
                return service;

            throw new InvalidOperationException($"No service for {typeof(T).Name} is registered.");
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            if (Services.TryGetValue(typeof(T), out object instance))
            {
                service = (T)instance;
                return true;
            }

            service = null;
            return false;
        }

        public static void Unregister<T>(T service) where T : class
        {
            if (TryGet<T>(out var existing) && ReferenceEquals(existing, service))
                Services.Remove(typeof(T));
        }
    }
}
