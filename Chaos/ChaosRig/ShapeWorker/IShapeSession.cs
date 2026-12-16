// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Contracts.Sequences;

namespace Cratis.Chronicle.Chaos;

/// <summary>Contract I/O for one attempt, before and after its registration waves.</summary>
internal interface IShapeSession : IAsyncDisposable
{
    /// <summary>Gets the first answered keep-alive.</summary>
    Task Connected { get; }

    /// <summary>Gets completion when the session ends, faulting on a definitive protocol failure.</summary>
    Task Closed { get; }

    /// <summary>Applies one complete registration wave and opens any observers it contains.</summary>
    /// <param name="wave">The contract requests to send.</param>
    /// <param name="subscriber">The responder for observer deliveries.</param>
    /// <param name="cancellation">The registration lifetime.</param>
    /// <returns>Completion of the wave's writes.</returns>
    Task Apply(ShapeWave wave, ShapeSubscriber subscriber, CancellationToken cancellation);

    /// <summary>Appends a marker, returning true only on an acknowledged success.</summary>
    /// <param name="request">The marker event to append.</param>
    /// <param name="cancellation">The operation lifetime.</param>
    /// <returns>Whether the append was acknowledged.</returns>
    Task<bool> Append(AppendRequest request, CancellationToken cancellation);

    /// <summary>Reads the materialized model for a marker, or null when unavailable.</summary>
    /// <param name="request">Identifies the materialized model and key.</param>
    /// <param name="cancellation">The operation lifetime.</param>
    /// <returns>The available materialized model, if any.</returns>
    Task<string?> Read(GetInstanceByKeyRequest request, CancellationToken cancellation);
}
