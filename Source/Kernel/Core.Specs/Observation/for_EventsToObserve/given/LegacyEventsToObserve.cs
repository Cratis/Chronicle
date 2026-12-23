// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Contracts.Observation;
using ProtoBuf;
using ContractReplayState = Cratis.Chronicle.Contracts.Observation.ReplayState;

namespace Cratis.Chronicle.Observation.for_EventsToObserve.given;

[ProtoContract]
public class LegacyEventsToObserve
{
    [ProtoMember(1)] public string Partition { get; set; } = string.Empty;
    [ProtoMember(2)] public IList<AppendedEvent> Events { get; set; } = [];
    [ProtoMember(3)] public ContractReplayState ReplayState { get; set; }
    [ProtoMember(4)] public ulong DeliveryId { get; set; }
    [ProtoMember(5)] public ulong DeliverWithinMilliseconds { get; set; }
    [ProtoMember(6)] public IList<PartitionEvents> Partitions { get; set; } = [];
    [ProtoMember(7)] public ObservationOrigin Origin { get; set; }
}
