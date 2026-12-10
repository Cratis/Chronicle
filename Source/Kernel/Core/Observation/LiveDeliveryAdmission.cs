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
/// The default is no limit. A configured limit of 1 or more bounds concurrent deliveries; a place is taken before dispatch so
/// waiting for it does not consume the subscriber's response deadline.
/// </remarks>
[Singleton]
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "The silo gate never uses AvailableWaitHandle; retaining the managed semaphore avoids disposal racing releases.")]
public class LiveDeliveryAdmission : ILiveDeliveryAdmission
{
    readonly SemaphoreSlim? _admission;

    /// <summary>
    /// Initializes a new instance of the <see cref="LiveDeliveryAdmission"/> class.
    /// </summary>
    /// <param name="options">The <see cref="ChronicleOptions"/>.</param>
    public LiveDeliveryAdmission(IOptions<ChronicleOptions> options)
        : this(options.Value.Observers.MaxConcurrentLiveDeliveries)
    {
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
    public Task WaitAsync(CancellationToken cancellationToken) => _admission?.WaitAsync(cancellationToken) ?? Task.CompletedTask;

    /// <inheritdoc/>
    public void Release() => _admission?.Release();
}
