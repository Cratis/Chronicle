// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf;
using ProtoBuf.Grpc.Configuration;

#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable SA1649 // File name should match first type name
#pragma warning disable PBN3013 // This fixture uses contract metadata only; it is never serialized.

namespace Cratis.Chronicle.Contracts.OptionalScalarsSecond;

[Service]
public interface IMeasurements
{
    [Operation]
    Task<Measurements> Read(Measurements request);
}

[ProtoContract]
public class Measurements
{
    [ProtoMember(1)]
    public IEnumerable<Measurement> Items { get; set; }

    [ProtoMember(2)]
    public IDictionary<string, MeasurementSummary> SummaryByName { get; set; }

    [ProtoMember(3)]
    public IDictionary<MeasurementKey, MeasurementTotals> TotalsByKey { get; set; }
}

[ProtoContract]
public class MeasurementKey
{
    [ProtoMember(1)]
    public string Name { get; set; }
}

[ProtoContract]
public class MeasurementTotals
{
    [ProtoMember(1)]
    public ulong? SampleTotal { get; set; }
}

[ProtoContract]
public class MeasurementSummary
{
    [ProtoMember(1)]
    public int? SampleCount { get; set; }
}

[ProtoContract]
public class Measurement
{
    [ProtoMember(2)]
    public int Count { get; set; }

    [ProtoMember(7)]
    public ulong? RecordId { get; set; }
}
