// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Sequences;

namespace Cratis.Chronicle.Server.Contracts.for_SequenceHistogramWindowResponse;

public class when_round_tripping_an_empty_window_through_protobuf : Specification
{
    SequenceHistogramWindowResponse _response;

    void Because()
    {
        using var stream = new MemoryStream();
        ProtoBuf.Serializer.Serialize(stream, new SequenceHistogramWindowResponse { Buckets = [], WasClamped = false });
        stream.Position = 0;
        _response = ProtoBuf.Serializer.Deserialize<SequenceHistogramWindowResponse>(stream);
    }

    [Fact] void should_return_an_empty_bucket_list() => _response.Buckets.ShouldBeEmpty();
}
