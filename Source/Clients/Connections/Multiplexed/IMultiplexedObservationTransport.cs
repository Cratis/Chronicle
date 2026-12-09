// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Multiplexed;

namespace Cratis.Chronicle.Connections.Multiplexed;

/// <summary>
/// Opens a shared observation call without coupling response delivery to request writes.
/// </summary>
internal interface IMultiplexedObservationTransport
{
    /// <summary>
    /// Opens the shared observation call.
    /// </summary>
    /// <param name="writes">Produces the outgoing batches.</param>
    /// <param name="receive">Handles each response.</param>
    /// <param name="end">Handles completion or failure of the call.</param>
    /// <param name="lifetime">The connection lifetime.</param>
    /// <returns>A shutdown action. Passing true allows a bounded drain on normal shutdown; false aborts the call.</returns>
    Action<bool> Open(
        Func<CancellationToken, IAsyncEnumerable<MultiplexedClientMessage>> writes,
        Action<MultiplexedServerMessage> receive,
        Action<Exception?> end,
        CancellationToken lifetime);
}
