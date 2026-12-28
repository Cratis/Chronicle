// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_reducing_a_page;

public class and_the_sink_refuses_one_partition_while_the_client_reduces : given.a_page_pipeline
{
    readonly FailedPartition _refusal = new("second", 0UL) { IsRefusalOnly = true };

    protected override ProjectionId? Owner => "the-reducer";

    void Establish()
    {
        var refused = Substitute.For<SinkEvent>((Key)"second", (EventSequenceNumber)1UL);
        refused.End().Returns(_refusal);
        _sink.Events["second"] = refused;
    }

    Task Because() => ReduceThePage();

    [Fact] void should_report_the_refusal() => _outcome.FailedPartitions.ShouldContainOnly([_refusal]);
    [Fact] void should_only_announce_the_changes_of_the_other_partitions() => _outcome.Notifications.Keys.Select(key => key.Value.ToString()).ShouldContainOnly(["first", "third"]);
}
