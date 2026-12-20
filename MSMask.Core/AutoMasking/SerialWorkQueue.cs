namespace MSMask.Core.AutoMasking
{
    /// <summary>
    /// Runs asynchronous jobs one at a time, in the order they were started.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The masking pipeline must not be used by two callers at the same time, and a screenshot can arrive
    /// while another one is still being masked. A job started with <see cref="RunAsync"/> waits until every
    /// job started before it has finished, then runs.
    /// </para>
    /// <para>
    /// A failed job does not stop the queue: the next job still runs, and only the failed job's own task
    /// reports the exception. A job continues on the synchronization context of the caller of
    /// <see cref="RunAsync"/>, so a job started on the user interface thread runs on it.
    /// </para>
    /// </remarks>
    public sealed class SerialWorkQueue
    {
        /// <summary>
        /// Protects <see cref="_tail"/>.
        /// </summary>
        private readonly object _lock = new();

        /// <summary>
        /// A task that completes when the last started job has finished. It never fails.
        /// </summary>
        private Task _tail = Task.CompletedTask;

        /// <summary>
        /// Runs a job after every job started before it has finished.
        /// </summary>
        /// <param name="work">The job.</param>
        /// <returns>A task that completes when the job has finished, and fails when the job fails.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="work"/> is <see langword="null"/>.</exception>
        public async Task RunAsync(Func<Task> work)
        {
            ArgumentNullException.ThrowIfNull(work);
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Task previous;
            lock (_lock)
            {
                previous = _tail;
                _tail = done.Task;
            }

            try
            {
                await previous;
                await work();
            }
            finally
            {
                done.SetResult();
            }
        }
    }
}
