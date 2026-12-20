namespace MSMask.Core.AutoMasking
{
    /// <summary>
    /// Tells when a file that another program is writing can be read.
    /// </summary>
    /// <remarks>
    /// A file system notification arrives as soon as a file is created, often before the program that writes
    /// it has finished. The file is taken as ready when it can be opened with no sharing at all (so no other
    /// program still has it open) and it is not empty.
    /// </remarks>
    public static class FileReadiness
    {
        /// <summary>
        /// Checks once whether a file can be read.
        /// </summary>
        /// <param name="path">The path of the file.</param>
        /// <returns>
        /// <see langword="true"/> when the file exists, is not empty and no other program has it open;
        /// otherwise <see langword="false"/>.
        /// </returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is <see langword="null"/> or empty.</exception>
        public static bool IsReady(string path)
        {
            ArgumentException.ThrowIfNullOrEmpty(path);
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
                return stream.Length > 0;
            }
            catch (IOException)
            {
                // Missing, locked by the writer, or on a drive that went away.
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Waits until a file can be read, checking it again and again.
        /// </summary>
        /// <param name="path">The path of the file.</param>
        /// <param name="timeout">How long to wait at most.</param>
        /// <param name="pollInterval">How long to wait between two checks.</param>
        /// <param name="cancellationToken">A token that cancels the wait.</param>
        /// <returns>
        /// <see langword="true"/> when the file became ready in time; <see langword="false"/> when the time ran out.
        /// </returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is <see langword="null"/> or empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when <paramref name="timeout"/> is negative or <paramref name="pollInterval"/> is not positive.
        /// </exception>
        /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
        public static async Task<bool> WaitUntilReadyAsync(string path, TimeSpan timeout, TimeSpan pollInterval,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrEmpty(path);
            ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(pollInterval, TimeSpan.Zero);

            long deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
            while (true)
            {
                if (IsReady(path))
                {
                    return true;
                }
                if (Environment.TickCount64 >= deadline)
                {
                    return false;
                }
                await Task.Delay(pollInterval, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
