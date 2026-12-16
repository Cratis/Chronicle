// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateConverters.when_round_tripping;

public class with_held_back_deliveries : Specification
{
    ObserverState _mongo;
    KernelObserverState _roundTripped;
    KernelObserverState _legacy;

    void Because()
    {
        _mongo = new KernelObserverState
        {
            Identifier = "some-observer",
            HeldBackDeliveries = [new HeldBackPartition("partition-one", 10UL, 12UL)]
        }.ToMongoDB();
        _roundTripped = _mongo.ToKernel();

        // A document written before the field existed deserializes with the property unset.
        _legacy = new ObserverState { Id = "some-observer" }.ToKernel();
    }

    [Fact] void should_persist_the_held_back_deliveries_in_the_mongodb_representation() =>
        _mongo.HeldBackDeliveries.Single().Last.Value.ShouldEqual(12UL);

    [Fact] void should_restore_the_held_back_deliveries_on_the_kernel_representation() =>
        _roundTripped.HeldBackDeliveries.Single().First.Value.ShouldEqual(10UL);

    [Fact] void should_read_a_legacy_document_without_held_back_deliveries() => _legacy.HeldBackDeliveries.ShouldBeNull();
}
