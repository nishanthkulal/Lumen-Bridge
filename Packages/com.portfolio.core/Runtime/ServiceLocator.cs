using System;
using System.Collections.Generic;

namespace Portfolio.Core
{
    /// <summary>
    /// Minimal service locator hosted by the persistent Core scene.
    /// Avoids scattered static singletons across gameplay systems.
    /// </summary>
    public static class ServiceLocator
    {
        private static readonly Dictionary<Type, object> Services = new Dictionary<Type, object>(16);

        public static void Register<T>(T instance) where T : class
        {
            if (instance == null) throw new ArgumentNullException(nameof(instance));
            Services[typeof(T)] = instance;
        }

        public static void Unregister<T>(T instance) where T : class
        {
            if (Services.TryGetValue(typeof(T), out object existing) && ReferenceEquals(existing, instance))
            {
                Services.Remove(typeof(T));
            }
        }

        public static T Get<T>() where T : class
        {
            if (Services.TryGetValue(typeof(T), out object service))
            {
                return (T)service;
            }
            return null;
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            if (Services.TryGetValue(typeof(T), out object obj))
            {
                service = (T)obj;
                return true;
            }
            service = null;
            return false;
        }

        public static void Clear()
        {
            Services.Clear();
        }
    }
}
