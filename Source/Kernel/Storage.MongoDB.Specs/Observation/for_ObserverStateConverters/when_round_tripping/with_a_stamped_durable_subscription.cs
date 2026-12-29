// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateConverters.when_round_tripping;

public class with_a_stamped_durable_subscription : Specification
{
    static readonly Guid _stamp = Guid.Parse("7b0f0c57-2a0f-4f57-9d0b-7a3c2f0e7a11");
    KernelObserverState _restored;
    KernelObserverState _savedByAnOlderServer;

    void Because()
    {
        _restored = RoundTrip(_stamp);
        _savedByAnOlderServer = RoundTrip(null);
    }

    [Fact] void should_keep_the_stamp() => _restored.DurableSubscription!.AlertLifecycleId.ShouldEqual(_stamp);
    [Fact] void should_read_a_record_without_a_stamp_as_unstamped() => _savedByAnOlderServer.DurableSubscription!.AlertLifecycleId.ShouldBeNull();

    static KernelObserverState RoundTrip(Guid? stamp) => BsonSerializer.Deserialize<ObserverState>(new KernelObserverState
    {
        Identifier = "observer",
        DurableSubscription = new(ObserverSubscriptionKind.ClientReactor, false, null, [new("connection-1", "silo-a")], AlertLifecycleId: stamp)
    }.ToMongoDB().ToBson()).ToKernel();
}
