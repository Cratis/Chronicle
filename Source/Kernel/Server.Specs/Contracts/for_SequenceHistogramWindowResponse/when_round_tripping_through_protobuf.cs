// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Sequences;

namespace Cratis.Chronicle.Server.Contracts.for_SequenceHistogramWindowResponse;

public class when_round_tripping_through_protobuf : Specification
{
    static readonly DateTimeOffset _from = new(2026, 5, 6, 11, 0, 0, TimeSpan.Zero);
    static readonly DateTimeOffset _to = new(2026, 5, 6, 12, 34, 0, TimeSpan.Zero);
    SequenceHistogramWindowResponse _response;

    void Because() => _response = RoundTrip(new SequenceHistogramWindowResponse
    {
        Buckets = [new() { From = _from, To = _from.AddHours(1), Count = 5 }],
        EffectiveFrom = _from,
        EffectiveTo = _to,
        WasClamped = true
    });

    [Fact] void should_preserve_the_effective_window() => ((DateTimeOffset)_response.EffectiveFrom, (DateTimeOffset)_response.EffectiveTo).ShouldEqual((_from, _to));
    [Fact] void should_preserve_the_clamped_flag() => _response.WasClamped.ShouldBeTrue();
    [Fact] void should_preserve_the_bucket_count() => _response.Buckets.Count().ShouldEqual(1);

    static T RoundTrip<T>(T value)
        where T : class
    {
        using var stream = new MemoryStream();
        ProtoBuf.Serializer.Serialize(stream, value);
        stream.Position = 0;
        return ProtoBuf.Serializer.Deserialize<T>(stream);
    }
}
