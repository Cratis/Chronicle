// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Kernel;

/// <summary>
/// Samples the managed heap without forcing collections. Read the peak after disposal.
/// </summary>
internal sealed class PeakHeapSampler : IAsyncDisposable
{
    readonly PeriodicTimer _timer = new(TimeSpan.FromMilliseconds(10));
    readonly Task _sampling;

    /// <summary>
    /// Initializes a new instance of the <see cref="PeakHeapSampler"/> class and starts sampling.
    /// </summary>
    internal PeakHeapSampler()
    {
        PeakBytes = GC.GetTotalMemory(forceFullCollection: false);
        _sampling = Sample();
    }

    /// <summary>
    /// Gets the highest sampled managed heap size in bytes.
    /// </summary>
    internal long PeakBytes { get; private set; }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _timer.Dispose();
        await _sampling;
        RecordSample();
    }

    async Task Sample()
    {
        while (await _timer.WaitForNextTickAsync())
        {
            RecordSample();
        }
    }

    void RecordSample() => PeakBytes = Math.Max(PeakBytes, GC.GetTotalMemory(forceFullCollection: false));
}
