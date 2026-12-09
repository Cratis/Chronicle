// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Observation.Multiplexed;
using Grpc.Core;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Connections.Multiplexed;

/// <summary>
/// Adapts direct calls to the in-process kernel's observation service.
/// </summary>
/// <param name="service">The in-process observation service.</param>
internal sealed class InProcessMultiplexedObservationTransport(IMultiplexedObservation service) : IMultiplexedObservationTransport
{
    /// <inheritdoc/>
    public Action<bool> Open(
        Func<CancellationToken, IAsyncEnumerable<MultiplexedClientMessage>> writes,
        Action<MultiplexedServerMessage> receive,
        Action<Exception?> end,
        CancellationToken lifetime)
    {
        var requests = Observable.Create<MultiplexedClientMessage>(async (observer, cancellationToken) =>
        {
            await foreach (var batch in writes(cancellationToken))
            {
                observer.OnNext(batch);
            }
        });
        var context = lifetime.CanBeCanceled ? new CallContext(new CallOptions(cancellationToken: lifetime)) : default;
        var subscription = service.Observe(requests, context).Subscribe(receive, end, () => end(null));
        return _ => subscription.Dispose();
    }
}
