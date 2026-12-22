// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf;

namespace Cratis.Chronicle.ReadModelExplorer.for_AllSnapshotsForReadModelRequest.given;

[ProtoContract]
public class LegacyAllSnapshotsForReadModelRequest
{
    [ProtoMember(1)] public string EventStore { get; set; } = string.Empty;
    [ProtoMember(2)] public string Namespace { get; set; } = string.Empty;
    [ProtoMember(3)] public string ReadModel { get; set; } = string.Empty;
    [ProtoMember(4)] public string ReadModelKey { get; set; } = string.Empty;
    [ProtoMember(5)] public string EventSequenceId { get; set; } = string.Empty;
    [ProtoMember(6)] public string Grouping { get; set; } = string.Empty;
}
