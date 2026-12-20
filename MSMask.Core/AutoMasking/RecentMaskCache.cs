namespace MSMask.Core.AutoMasking
{
    /// <summary>
    /// Remembers the images masked in the last moments, so the same screenshot is not masked twice and a
    /// masked image is not masked again.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Windows+PrintScreen puts a screenshot on the clipboard and saves it as a file at the same time. The
    /// first copy is masked; the second one finds the result here by its <see cref="ImageFingerprint"/> and
    /// reuses it.
    /// </para>
    /// <para>
    /// Writing a masked image back to the clipboard or to the file raises a new notification for it. Its
    /// fingerprint is remembered too, so <see cref="IsOwnOutput"/> can tell that it needs no work.
    /// </para>
    /// <para>
    /// Entries are forgotten after <see cref="Lifetime"/>. The class is safe to use from several threads.
    /// </para>
    /// </remarks>
    public sealed class RecentMaskCache
    {
        /// <summary>
        /// Protects <see cref="_results"/> and <see cref="_outputs"/>.
        /// </summary>
        private readonly object _lock = new();

        /// <summary>
        /// The results by the fingerprint of the original image, with the time they were added.
        /// </summary>
        private readonly Dictionary<string, (MaskOutcome Outcome, DateTimeOffset Added)> _results = [];

        /// <summary>
        /// The fingerprints of the masked images that were written, with the time they were added.
        /// </summary>
        private readonly Dictionary<string, DateTimeOffset> _outputs = [];

        /// <summary>
        /// The clock, replaceable in tests.
        /// </summary>
        private readonly TimeProvider _time;

        /// <summary>
        /// Initializes a new instance of the <see cref="RecentMaskCache"/> class.
        /// </summary>
        /// <param name="lifetime">How long an entry is remembered.</param>
        /// <param name="time">The clock, or <see langword="null"/> for the system clock.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lifetime"/> is not positive.</exception>
        public RecentMaskCache(TimeSpan lifetime, TimeProvider? time = null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
            Lifetime = lifetime;
            _time = time ?? TimeProvider.System;
        }

        /// <summary>
        /// Gets how long an entry is remembered.
        /// </summary>
        public TimeSpan Lifetime { get; }

        /// <summary>
        /// Remembers the result of masking an image.
        /// </summary>
        /// <param name="originalFingerprint">The fingerprint of the image that was masked.</param>
        /// <param name="outcome">The result.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="originalFingerprint"/> is <see langword="null"/> or empty.</exception>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="outcome"/> is <see langword="null"/>.</exception>
        public void Add(string originalFingerprint, MaskOutcome outcome)
        {
            ArgumentException.ThrowIfNullOrEmpty(originalFingerprint);
            ArgumentNullException.ThrowIfNull(outcome);
            lock (_lock)
            {
                DateTimeOffset now = _time.GetUtcNow();
                RemoveExpired(now);
                _results[originalFingerprint] = (outcome, now);
                if (outcome.MaskedFingerprint is { } masked)
                {
                    _outputs[masked] = now;
                }
            }
        }

        /// <summary>
        /// Looks up the result of masking an image that was seen a moment ago.
        /// </summary>
        /// <param name="originalFingerprint">The fingerprint of the image.</param>
        /// <param name="outcome">The remembered result, or <see langword="null"/> when there is none.</param>
        /// <returns><see langword="true"/> when a result is remembered; otherwise <see langword="false"/>.</returns>
        public bool TryGet(string originalFingerprint, out MaskOutcome? outcome)
        {
            lock (_lock)
            {
                RemoveExpired(_time.GetUtcNow());
                bool found = _results.TryGetValue(originalFingerprint, out var entry);
                outcome = found ? entry.Outcome : null;
                return found;
            }
        }

        /// <summary>
        /// Tells whether an image is a masked image that was produced a moment ago.
        /// </summary>
        /// <param name="fingerprint">The fingerprint of the image.</param>
        /// <returns><see langword="true"/> when the image is one of the remembered masked images.</returns>
        public bool IsOwnOutput(string fingerprint)
        {
            lock (_lock)
            {
                RemoveExpired(_time.GetUtcNow());
                return _outputs.ContainsKey(fingerprint);
            }
        }

        /// <summary>
        /// Forgets the entries older than <see cref="Lifetime"/>. The caller holds the lock.
        /// </summary>
        /// <param name="now">The current time.</param>
        private void RemoveExpired(DateTimeOffset now)
        {
            foreach (string key in _results.Where(p => now - p.Value.Added >= Lifetime).Select(p => p.Key).ToList())
            {
                _results.Remove(key);
            }
            foreach (string key in _outputs.Where(p => now - p.Value >= Lifetime).Select(p => p.Key).ToList())
            {
                _outputs.Remove(key);
            }
        }
    }
}
