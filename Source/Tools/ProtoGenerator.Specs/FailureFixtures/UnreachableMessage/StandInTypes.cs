// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf;
using ProtoBuf.Grpc.Configuration;

#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable SA1649 // File name should match first type name
#pragma warning disable PBN3013 // These fixtures are used to generate schema, not serialize payloads.

namespace Cratis.Chronicle.Contracts.OptionalScalarsUnreachable;

[Service]
public interface IMeasurements
{
    [Operation]
    Task<Envelope> Read(Envelope request);
}

[ProtoContract(ImplicitFields = ImplicitFields.AllPublic)]
public class Envelope
{
    // The model follows this implicit field. It is deliberately not a declared ProtoMember.
    public Measurement Sample { get; set; }
}

[ProtoContract]
public class Measurement
{
    [ProtoMember(1)]
    public int Count { get; set; }
}
