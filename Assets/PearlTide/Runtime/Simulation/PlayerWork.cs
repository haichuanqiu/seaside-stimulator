using System;
using System.Threading;
using System.Threading.Tasks;

namespace PearlTide.Simulation
{
    // Web players have no managed worker pool. Run one unit on the calling thread.
    // Callers that upload geometry already yield between batches; a synchronous
    // layout flush must never wait for a future player-loop continuation.
    public static class PlayerWork
    {
        public static Task<T> Run<T>(Func<T> compute, CancellationToken token = default)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (token.IsCancellationRequested) return Task.FromCanceled<T>(token);
            try { return Task.FromResult(compute()); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return Task.FromCanceled<T>(token); }
            catch (Exception e) { return Task.FromException<T>(e); }
#else
            return Task.Run(compute, token);
#endif
        }

        public static Task Run(Action action, CancellationToken token = default)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return Run(() => { action(); return true; }, token);
#else
            return Task.Run(action, token);
#endif
        }
    }
}
