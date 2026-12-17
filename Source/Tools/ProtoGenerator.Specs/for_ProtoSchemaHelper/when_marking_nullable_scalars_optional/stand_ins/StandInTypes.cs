// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf;

#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable SA1649 // File name should match first type name
#pragma warning disable PBN3013 // This fixture uses contract metadata only; it is never serialized.

namespace Cratis.Chronicle.Tools.ProtoGenerator.for_ProtoSchemaHelper.when_marking_nullable_scalars_optional.stand_ins;

public enum State
{
    Unknown = 0,
    Finished = 1
}

[ProtoContract]
public class TypeWithNullableScalars
{
    [ProtoMember(8)]
    public ulong? MutationEpoch { get; set; }

    [ProtoMember(2, Name = "Count")]
    public int? RenamedCount { get; set; }

    [ProtoMember(3)]
    public State? State { get; set; }

    [ProtoMember(4)]
    public Guid? Id { get; set; }

    [ProtoMember(5)]
    public string? Name { get; set; }

    [ProtoMember(6)]
    public ulong Tail { get; set; }
}
