using MSMask.Core.AutoMasking;
using SkiaSharp;

namespace MSMask.Core.Tests
{
    /// <summary>
    /// Tests for the helpers that mask screenshots as they are taken: the work queue, the clipboard decisions,
    /// the file-ready wait, the image fingerprint and the cache of recent results.
    /// </summary>
    public class AutoMaskingTests
    {
        /// <summary>
        /// Jobs run one at a time, in the order they were started, even when an earlier job takes longer.
        /// </summary>
        [Fact]
        public async Task SerialWorkQueue_RunsJobsOneAtATimeInOrder()
        {
            var queue = new SerialWorkQueue();
            var order = new List<int>();
            int running = 0;
            int maxRunning = 0;

            async Task Job(int id, int delayMs)
            {
                int now = Interlocked.Increment(ref running);
                lock (order)
                {
                    maxRunning = Math.Max(maxRunning, now);
                }
                await Task.Delay(delayMs);
                lock (order)
                {
                    order.Add(id);
                }
                Interlocked.Decrement(ref running);
            }

            Task first = queue.RunAsync(() => Job(1, 150));
            Task second = queue.RunAsync(() => Job(2, 10));
            Task third = queue.RunAsync(() => Job(3, 10));
            await Task.WhenAll(first, second, third);

            Assert.Equal([1, 2, 3], order);
            Assert.Equal(1, maxRunning);
        }

        /// <summary>
        /// A failed job reports its own exception and does not stop the jobs after it.
        /// </summary>
        [Fact]
        public async Task SerialWorkQueue_FailedJob_DoesNotStopTheQueue()
        {
            var queue = new SerialWorkQueue();
            Task failing = queue.RunAsync(() => throw new InvalidOperationException("boom"));
            bool ran = false;
            Task next = queue.RunAsync(() =>
            {
                ran = true;
                return Task.CompletedTask;
            });

            await Assert.ThrowsAsync<InvalidOperationException>(() => failing);
            await next;
            Assert.True(ran);
        }

        /// <summary>
        /// An image written by another program is masked once; the same change reported twice is not.
        /// </summary>
        [Fact]
        public void ClipboardChangeFilter_NewImage_IsProcessedOnce()
        {
            var filter = new ClipboardChangeFilter();
            Assert.True(filter.ShouldProcess(10, hasImage: true, hasOwnMarker: false));
            Assert.False(filter.ShouldProcess(10, hasImage: true, hasOwnMarker: false));
            Assert.True(filter.ShouldProcess(11, hasImage: true, hasOwnMarker: false));
        }

        /// <summary>
        /// Text on the clipboard, an image carrying the private format and the application's own write are skipped.
        /// </summary>
        [Fact]
        public void ClipboardChangeFilter_TextOrOwnWrite_IsSkipped()
        {
            var filter = new ClipboardChangeFilter();
            Assert.False(filter.ShouldProcess(5, hasImage: false, hasOwnMarker: false));
            Assert.False(filter.ShouldProcess(6, hasImage: true, hasOwnMarker: true));

            filter.RecordOwnWrite(7);
            Assert.False(filter.ShouldProcess(7, hasImage: true, hasOwnMarker: false));
            Assert.True(filter.ShouldProcess(8, hasImage: true, hasOwnMarker: false));
        }

        /// <summary>
        /// The masked image replaces the clipboard only when nothing was copied since the image was read.
        /// </summary>
        [Fact]
        public void ClipboardChangeFilter_CanReplace_OnlyWhenUnchanged()
        {
            Assert.True(ClipboardChangeFilter.CanReplace(20, 20));
            Assert.False(ClipboardChangeFilter.CanReplace(20, 21));
        }

        /// <summary>
        /// A file held open without sharing by its writer becomes ready once the writer closes it.
        /// </summary>
        [Fact]
        public async Task FileReadiness_WaitsUntilWriterClosesTheFile()
        {
            string path = Path.Combine(Path.GetTempPath(), $"msmask_ready_{Guid.NewGuid():N}.png");
            try
            {
                var writer = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                writer.Write([1, 2, 3]);
                writer.Flush();
                Assert.False(FileReadiness.IsReady(path));

                Task<bool> wait = FileReadiness.WaitUntilReadyAsync(path, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(20));
                await Task.Delay(150);
                Assert.False(wait.IsCompleted);
                writer.Dispose();

                Assert.True(await wait);
            }
            finally
            {
                File.Delete(path);
            }
        }

        /// <summary>
        /// The wait gives up after the timeout when the file stays locked, and an empty or missing file is not ready.
        /// </summary>
        [Fact]
        public async Task FileReadiness_LockedEmptyOrMissingFile_IsNotReady()
        {
            string path = Path.Combine(Path.GetTempPath(), $"msmask_ready_{Guid.NewGuid():N}.png");
            try
            {
                using (var writer = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    writer.WriteByte(1);
                    Assert.False(await FileReadiness.WaitUntilReadyAsync(path, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(20)));
                }
                File.WriteAllBytes(path, []);
                Assert.False(FileReadiness.IsReady(path));
            }
            finally
            {
                File.Delete(path);
            }
            Assert.False(FileReadiness.IsReady(path));
        }

        /// <summary>
        /// Two images with the same colours have the same fingerprint, even when they are stored with different
        /// alpha types; a single different pixel changes it.
        /// </summary>
        [Fact]
        public void ImageFingerprint_DependsOnColoursOnly()
        {
            using SKBitmap opaque = Filled(SKAlphaType.Opaque, 255);
            using SKBitmap unpremul = Filled(SKAlphaType.Unpremul, 255);
            using SKBitmap changed = Filled(SKAlphaType.Opaque, 255);
            changed.SetPixel(3, 2, SKColors.Black);

            Assert.Equal(ImageFingerprint.Compute(opaque), ImageFingerprint.Compute(unpremul));
            Assert.NotEqual(ImageFingerprint.Compute(opaque), ImageFingerprint.Compute(changed));
        }

        /// <summary>
        /// A result is found by the original's fingerprint, the masked image is recognized as own output,
        /// and both are forgotten after the lifetime.
        /// </summary>
        [Fact]
        public void RecentMaskCache_RemembersResultsForTheirLifetime()
        {
            var time = new ManualTime();
            var cache = new RecentMaskCache(TimeSpan.FromSeconds(60), time);
            var outcome = new MaskOutcome(3, [1, 2, 3], "MASKED");
            cache.Add("ORIGINAL", outcome);

            Assert.True(cache.TryGet("ORIGINAL", out MaskOutcome? found));
            Assert.Same(outcome, found);
            Assert.True(cache.IsOwnOutput("MASKED"));
            Assert.False(cache.IsOwnOutput("ORIGINAL"));
            Assert.False(cache.TryGet("OTHER", out _));

            time.Now += TimeSpan.FromSeconds(61);
            Assert.False(cache.TryGet("ORIGINAL", out _));
            Assert.False(cache.IsOwnOutput("MASKED"));
        }

        /// <summary>
        /// An image in which nothing was found is remembered too, so its second copy is not read again.
        /// </summary>
        [Fact]
        public void RecentMaskCache_CleanResult_IsRemembered()
        {
            var cache = new RecentMaskCache(TimeSpan.FromSeconds(60));
            cache.Add("CLEAN", MaskOutcome.Clean);
            Assert.True(cache.TryGet("CLEAN", out MaskOutcome? found));
            Assert.Null(found!.MaskedPng);
        }

        /// <summary>
        /// Creates a small image filled with one colour.
        /// </summary>
        /// <param name="alphaType">The alpha type of the image.</param>
        /// <param name="alpha">The alpha value of every pixel.</param>
        /// <returns>A new 8 × 6 bitmap. The caller must dispose it.</returns>
        private static SKBitmap Filled(SKAlphaType alphaType, byte alpha)
        {
            var bitmap = new SKBitmap(new SKImageInfo(8, 6, SKColorType.Bgra8888, alphaType));
            bitmap.Erase(new SKColor(200, 120, 40, alpha));
            return bitmap;
        }

        /// <summary>
        /// A clock that only moves when a test moves it.
        /// </summary>
        private sealed class ManualTime : TimeProvider
        {
            /// <summary>
            /// Gets or sets the current time.
            /// </summary>
            public DateTimeOffset Now { get; set; } = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

            /// <inheritdoc/>
            public override DateTimeOffset GetUtcNow() => Now;
        }
    }
}
