// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_reducing_a_page;

public class and_the_sink_has_refused_one_partition : given.a_page_pipeline
{
    readonly FailedPartition _refusal = new("second", 0UL) { IsRefusalOnly = true };
    SinkEvent _refused;
    SinkEvent _accepted;

    protected override ProjectionId? Owner => "the-reducer";

    void Establish()
    {
        _refused = Substitute.For<SinkEvent>((Key)"second", (EventSequenceNumber)1UL);
        _refused.IsRefused.Returns(true);
        _refused.End().Returns(_refusal);
        _accepted = Substitute.For<SinkEvent>((Key)"first", (EventSequenceNumber)0UL);
        _accepted.End().Returns((FailedPartition?)null);
        _sink.Events["first"] = _accepted;
        _sink.Events["second"] = _refused;
    }

    Task Because() => ReduceThePage();

    [Fact] void should_not_give_the_refused_partition_to_the_client() => _reducerCalls.Single().Select(partition => partition.Key.Value.ToString()).ShouldContainOnly(["first", "third"]);
    [Fact] void should_write_the_other_partitions() => _sink.Durable.ShouldContainOnly(["first", "third"]);
    [Fact] void should_report_the_refusal() => _outcome.FailedPartitions.ShouldContainOnly([_refusal]);
    [Fact] void should_close_the_event_of_the_refused_partition() => _refused.Received().Dispose();
    [Fact] void should_close_the_event_of_the_other_partition() => _accepted.Received().Dispose();
}
