// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using ProtoBuf;
using ContractReplayState = Cratis.Chronicle.Contracts.Observation.ReplayState;

namespace Cratis.Chronicle.Observation.Reducers.for_ReduceOperationMessage.given;

[ProtoContract]
public class LegacyReduceOperationMessage
{
    [ProtoMember(1)] public string Partition { get; set; } = string.Empty;
    [ProtoMember(2)] public string? InitialState { get; set; }
    [ProtoMember(3)] public IList<AppendedEvent> Events { get; set; } = [];
    [ProtoMember(4)] public ContractReplayState ReplayState { get; set; }
    [ProtoMember(5)] public ulong DeliveryId { get; set; }
    [ProtoMember(6)] public ulong DeliverWithinMilliseconds { get; set; }
    [ProtoMember(7)] public IList<ReducerPartition> Partitions { get; set; } = [];
    [ProtoMember(8)] public ObservationOrigin Origin { get; set; }
    [ProtoMember(9)] public bool InitialStateUnchanged { get; set; }
}
