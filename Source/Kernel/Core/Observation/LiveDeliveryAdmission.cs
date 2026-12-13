// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Configuration;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents the silo-wide implementation of <see cref="ILiveDeliveryAdmission"/>.
/// </summary>
/// <remarks>
/// The limit defaults to a value computed from the number of processors on the silo, never below <see cref="MinimumAutomaticLimit"/>.
/// A configured limit of 1 or more replaces it; a configured 0 means no limit. A place is taken before dispatch.
/// A delivery that finds every place taken is not made to wait: the caller moves the observer to catch-up, so a place holder
/// that awaits work another observer must do (a reactor chain) can never be starved by a saturated gate.
/// </remarks>
[Singleton]
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "The silo gate never uses AvailableWaitHandle; retaining the managed semaphore avoids disposal racing releases.")]
public class LiveDeliveryAdmission : ILiveDeliveryAdmission
{
    /// <summary>
    /// The lowest limit computed automatically, however few processors the silo has.
    /// </summary>
    internal const int MinimumAutomaticLimit = 8;

    /// <summary>
    /// How many live deliveries per processor the automatic limit allows; deliveries wait on grain calls, not on the processor.
    /// </summary>
    internal const int AutomaticLimitPerProcessor = 4;

    readonly SemaphoreSlim? _admission;

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveDeliveryAdmission"/> class.
    /// </summary>
    /// <param name="options">The <see cref="ChronicleOptions"/>.</param>
    /// <param name="logger">The <see cref="ILogger{TCategoryName}"/> the effective limit is logged to.</param>
    public LiveDeliveryAdmission(IOptions<ChronicleOptions> options, ILogger<LiveDeliveryAdmission> logger)
        : this(ResolveLimit(options.Value.Observers.MaxConcurrentLiveDeliveries, Environment.ProcessorCount))
    {
        logger.LiveDeliveryLimit(Limit, options.Value.Observers.MaxConcurrentLiveDeliveries is null);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveDeliveryAdmission"/> class.
    /// </summary>
    /// <param name="configuredLimit">The configured limit; below 1 means deliveries are not limited.</param>
    internal LiveDeliveryAdmission(int configuredLimit)
    {
        Limit = Math.Max(configuredLimit, 0);
        _admission = Limit > 0 ? new(Limit, Limit) : null;
    }

    /// <inheritdoc/>
    public int Limit { get; }

    /// <inheritdoc/>
    public int InProgress => _admission is null ? 0 : Limit - _admission.CurrentCount;

    /// <inheritdoc/>
    public bool TryEnter() => _admission?.Wait(0) ?? true;

    /// <inheritdoc/>
    public Task WaitAsync(CancellationToken cancellationToken) => _admission?.WaitAsync(cancellationToken) ?? Task.CompletedTask;

    /// <inheritdoc/>
    public void Release() => _admission?.Release();

    /// <summary>
    /// Resolves the effective limit.
    /// </summary>
    /// <param name="configured">The configured limit; null for the automatic one, below 1 for no limit.</param>
    /// <param name="processorCount">The number of processors on the silo.</param>
    /// <returns>The limit to apply; 0 means deliveries are not limited.</returns>
    internal static int ResolveLimit(int? configured, int processorCount) =>
        configured ?? Math.Max(MinimumAutomaticLimit, processorCount * AutomaticLimitPerProcessor);
}
