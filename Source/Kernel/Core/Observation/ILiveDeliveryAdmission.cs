// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Bounds how many live observer deliveries one silo dispatches at the same time.
/// </summary>
/// <remarks>
/// One event that many subscribed observers watch for is routed to all their lanes. A lane takes a place here before
/// dispatching a delivery and gives it back once the delivery settles, so a burst does not call every observer at once.
/// </remarks>
public interface ILiveDeliveryAdmission
{
    /// <summary>
    /// Gets the number of live observer deliveries this silo dispatches at the same time, or 0 when deliveries are not limited.
    /// </summary>
    int Limit { get; }

    /// <summary>
    /// Gets the number of live deliveries in progress.
    /// </summary>
    int InProgress { get; }

    /// <summary>
    /// Takes a place to dispatch a live delivery if one is free, without waiting.
    /// </summary>
    /// <returns>True when the caller holds a place, which it gives back with <see cref="Release"/>, or when deliveries are not limited; false when every place is taken.</returns>
    bool TryEnter();

    /// <summary>
    /// Waits for a place to dispatch a live delivery.
    /// </summary>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> that stops waiting.</param>
    /// <returns>A task that completes once the caller holds a place, which it gives back with <see cref="Release"/>.</returns>
    Task WaitAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Gives back a place taken by <see cref="WaitAsync"/>.
    /// </summary>
    void Release();
}
