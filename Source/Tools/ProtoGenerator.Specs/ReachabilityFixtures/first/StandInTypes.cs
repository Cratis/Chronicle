// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf;
using ProtoBuf.Grpc.Configuration;

#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable SA1649 // File name should match first type name
#pragma warning disable PBN3013 // This fixture uses contract metadata only; it is never serialized.

namespace Cratis.Chronicle.Contracts.OptionalScalarsFirst;

[Service]
public interface IMeasurements
{
    [Operation]
    Task<Measurement> Read(Measurement request);
}

[ProtoContract]
public class Measurement
{
    [ProtoMember(2)]
    public int? Count { get; set; }

    [ProtoMember(7)]
    public ulong RecordId { get; set; }
}
