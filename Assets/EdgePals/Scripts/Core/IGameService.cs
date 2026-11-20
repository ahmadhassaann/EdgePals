namespace EdgePals.Core
{
    /// <summary>
    /// Contract for every long-lived EdgePals system owned by <see cref="GameBootstrap"/>.
    /// Services are created once at boot, registered in <see cref="ServiceLocator"/>,
    /// and torn down when the application closes.
    /// </summary>
    public interface IGameService
    {
        /// <summary>Called once by GameBootstrap. Must be safe to call on a fresh instance.</summary>
        void Initialize();

        /// <summary>Called once on shutdown. Must release events and flush pending data.</summary>
        void Shutdown();
    }
}
