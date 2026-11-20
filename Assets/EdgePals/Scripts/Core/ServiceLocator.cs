using System;
using System.Collections.Generic;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Core
{
    /// <summary>
    /// Minimal registry for the game's long-lived services.
    ///
    /// Exists so gameplay code can reach systems without FindObjectOfType or
    /// singleton chains (see technical principle 6). Lookups are dictionary hits,
    /// so they are cheap, but callers should still cache the reference in Awake/Start
    /// rather than resolving every frame.
    ///
    /// Only GameBootstrap should register or unregister services.
    /// </summary>
    public static class ServiceLocator
    {
        private static readonly Dictionary<Type, object> Services = new Dictionary<Type, object>(8);

        /// <summary>Number of services currently registered. Useful for diagnostics and tests.</summary>
        public static int Count => Services.Count;

        /// <summary>
        /// Registers a service under the interface/type <typeparamref name="T"/>.
        /// Always register via the interface, e.g. Register&lt;ISaveService&gt;(saveService).
        /// </summary>
        public static void Register<T>(T service) where T : class
        {
            if (service == null)
            {
                GameLog.Error($"ServiceLocator.Register<{typeof(T).Name}> was given null. Ignored.");
                return;
            }

            Type key = typeof(T);
            if (Services.ContainsKey(key))
            {
                GameLog.Warning($"Service '{key.Name}' was already registered. Replacing the previous instance.");
                Services[key] = service;
                return;
            }

            Services.Add(key, service);
        }

        /// <summary>
        /// Returns the registered service, or null (with an error log) if it is missing.
        /// Callers are expected to null-check when the service is optional.
        /// </summary>
        public static T Get<T>() where T : class
        {
            if (Services.TryGetValue(typeof(T), out object service))
            {
                return service as T;
            }

            GameLog.Error(
                $"Service '{typeof(T).Name}' is not registered. " +
                "Did the game start from the Bootstrap scene?");
            return null;
        }

        /// <summary>Non-logging lookup for optional dependencies.</summary>
        public static bool TryGet<T>(out T service) where T : class
        {
            if (Services.TryGetValue(typeof(T), out object found))
            {
                service = found as T;
                return service != null;
            }

            service = null;
            return false;
        }

        public static bool IsRegistered<T>() where T : class
        {
            return Services.ContainsKey(typeof(T));
        }

        public static void Unregister<T>() where T : class
        {
            Services.Remove(typeof(T));
        }

        /// <summary>Drops every registration. Called by GameBootstrap during shutdown.</summary>
        public static void Clear()
        {
            Services.Clear();
        }

        /// <summary>
        /// Static state survives play-mode restarts when "Enter Play Mode Options"
        /// has domain reload disabled, which would leave stale services behind.
        /// This clears the registry at the start of every play session.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Services.Clear();
        }
    }
}
