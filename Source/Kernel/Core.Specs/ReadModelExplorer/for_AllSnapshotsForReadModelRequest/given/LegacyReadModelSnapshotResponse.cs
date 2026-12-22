// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Primitives;
using ProtoBuf;

namespace Cratis.Chronicle.ReadModelExplorer.for_AllSnapshotsForReadModelRequest.given;

[ProtoContract]
public class LegacyReadModelSnapshotResponse
{
    [ProtoMember(1, IsRequired = true)] public SerializableDateTimeOffset Occurred { get; set; } = new();
    [ProtoMember(2)] public Guid CorrelationId { get; set; }
    [ProtoMember(3)] public string Instance { get; set; } = string.Empty;
    [ProtoMember(4)] public IList<Cratis.Chronicle.Contracts.ReadModelExplorer.Event> Events { get; set; } = [];
}
