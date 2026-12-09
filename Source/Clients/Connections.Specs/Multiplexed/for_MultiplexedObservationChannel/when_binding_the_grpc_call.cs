// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.Observation.Multiplexed;

namespace Cratis.Chronicle.Connections.Multiplexed.for_MultiplexedObservationChannel;

public class when_binding_the_grpc_call : given.a_scripted_grpc_observation_call
{
    async Task Because()
    {
        var service = _clientFactory.CreateClient<IMultiplexedObservation>(_invoker);
        using var boundCall = service.Observe(Observable.Never<MultiplexedClientMessage>()).Subscribe();
        var shutdown = Transport.Open(_ => AsyncEnumerable.Empty<MultiplexedClientMessage>(), _ => { }, _ => { }, CancellationToken.None);
        shutdown(false);
        await _disposedAfterCompletingRequests.Task.WaitAsync(_deadline);
    }

    [Fact] void should_use_the_same_full_method_name_as_protobuf_net() => _methods[1].FullName.ShouldEqual(_methods[0].FullName);
}
