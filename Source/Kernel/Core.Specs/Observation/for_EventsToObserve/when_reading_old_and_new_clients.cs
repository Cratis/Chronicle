// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using ProtoBuf;
using ContractMessage = Cratis.Chronicle.Contracts.Observation.EventsToObserve;
using ContractReplayState = Cratis.Chronicle.Contracts.Observation.ReplayState;

namespace Cratis.Chronicle.Observation.for_EventsToObserve;

public class when_reading_old_and_new_clients
{
    [Fact]
    public void should_read_a_legacy_delivery_without_a_parent()
    {
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, new given.LegacyEventsToObserve { Partition = "partition", DeliveryId = 12 });
        stream.Position = 0;
        var message = Serializer.Deserialize<ContractMessage>(stream);
        message.DeliveryId.ShouldEqual(12UL);
        message.TraceParent.ShouldBeNull();
    }

    [Fact]
    public void should_leave_an_omitted_partition_unset_in_both_directions()
    {
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, new given.LegacyEventsToObserve { DeliveryId = 12 });
        stream.Position = 0;
        Serializer.Deserialize<ContractMessage>(stream).Partition.ShouldBeNull();

        stream.SetLength(0);
        Serializer.Serialize(stream, new ContractMessage { DeliveryId = 12 });
        stream.Position = 0;
        Serializer.Deserialize<given.LegacyEventsToObserve>(stream).Partition.ShouldBeNull();
    }

    [Fact]
    public void should_keep_every_original_field_readable_to_an_old_client()
    {
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, new ContractMessage
        {
            Partition = "partition",
            Events = [new() { Content = "{}" }],
            ReplayState = ContractReplayState.BeginReplayPartition,
            DeliveryId = 12,
            DeliverWithinMilliseconds = 34,
            Partitions = [new() { Partition = "page-partition" }],
            Origin = ObservationOrigin.Live,
            TraceParent = "00-11111111111111111111111111111111-2222222222222222-01"
        });
        stream.Position = 0;
        var message = Serializer.Deserialize<given.LegacyEventsToObserve>(stream);
        message.Partition.ShouldEqual("partition");
        message.Events.Single().Content.ShouldEqual("{}");
        message.ReplayState.ShouldEqual(ContractReplayState.BeginReplayPartition);
        message.DeliveryId.ShouldEqual(12UL);
        message.DeliverWithinMilliseconds.ShouldEqual(34UL);
        message.Partitions.Single().Partition.ShouldEqual("page-partition");
        message.Origin.ShouldEqual(ObservationOrigin.Live);
    }
}
