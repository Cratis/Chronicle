// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Configuration;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents the silo-wide implementation of <see cref="ILiveDeliveryAdmission"/>.
/// </summary>
/// <remarks>
/// The default limit is the one that bounds subscriptions (<see cref="SubscriptionAdmission.ResolveLimit(int, int)"/>): two per
/// processor, at least 4 and at most 16. A place is taken before dispatch so waiting for it does not consume the subscriber's
/// response deadline.
/// </remarks>
[Singleton]
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "The silo gate never uses AvailableWaitHandle; retaining the managed semaphore avoids disposal racing releases.")]
public class LiveDeliveryAdmission : ILiveDeliveryAdmission
{
    readonly SemaphoreSlim _admission;

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveDeliveryAdmission"/> class.
    /// </summary>
    /// <param name="options">The <see cref="ChronicleOptions"/>.</param>
    public LiveDeliveryAdmission(IOptions<ChronicleOptions> options)
        : this(options.Value.Observers.MaxConcurrentLiveDeliveries, Environment.ProcessorCount)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveDeliveryAdmission"/> class.
    /// </summary>
    /// <param name="configuredLimit">The configured limit; below 1 selects the automatic limit.</param>
    /// <param name="processorCount">The number of processors the automatic limit is derived from.</param>
    internal LiveDeliveryAdmission(int configuredLimit, int processorCount)
    {
        Limit = SubscriptionAdmission.ResolveLimit(configuredLimit, processorCount);
        _admission = new(Limit, Limit);
    }

    /// <inheritdoc/>
    public int Limit { get; }

    /// <inheritdoc/>
    public int InProgress => Limit - _admission.CurrentCount;

    /// <inheritdoc/>
    public Task WaitAsync(CancellationToken cancellationToken) => _admission.WaitAsync(cancellationToken);

    /// <inheritdoc/>
    public void Release() => _admission.Release();
}
