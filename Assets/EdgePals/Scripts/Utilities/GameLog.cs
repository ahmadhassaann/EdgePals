using System.Diagnostics;

namespace EdgePals.Utilities
{
    /// <summary>
    /// Thin logging wrapper for EdgePals.
    ///
    /// Info/Warning calls are compiled out of release player builds via
    /// <see cref="ConditionalAttribute"/>, so gameplay code can log freely without
    /// paying string/allocation costs on the low-end target device.
    /// Errors are always kept because they indicate real problems.
    /// </summary>
    public static class GameLog
    {
        private const string Prefix = "[EdgePals] ";

        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public static void Info(string message, UnityEngine.Object context = null)
        {
            UnityEngine.Debug.Log(Prefix + message, context);
        }

        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public static void Warning(string message, UnityEngine.Object context = null)
        {
            UnityEngine.Debug.LogWarning(Prefix + message, context);
        }

        /// <summary>Always compiled in. Use for states the game cannot recover from silently.</summary>
        public static void Error(string message, UnityEngine.Object context = null)
        {
            UnityEngine.Debug.LogError(Prefix + message, context);
        }
    }
}
