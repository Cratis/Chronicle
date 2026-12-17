// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf;

#pragma warning disable SA1649 // File name should match first type name
#pragma warning disable PBN3013 // These fixtures are used to generate schema, not serialize payloads.

namespace Cratis.Chronicle.Contracts.OptionalScalarsConflict.Responses;

[ProtoContract]
public class Measurement
{
    [ProtoMember(2)]
    public int Count { get; set; }

    [ProtoMember(7)]
    public ulong? RecordId { get; set; }
}
