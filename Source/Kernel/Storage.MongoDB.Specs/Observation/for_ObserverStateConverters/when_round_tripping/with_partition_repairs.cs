// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateConverters.when_round_tripping;

public class with_partition_repairs : Specification
{
    const string Element = "partitionRepairs";
    static readonly PartitionRepairState _selected = new("a", PartitionRepairReason.Requested, PartitionRepairScope.Partition, new(42UL, true, [new("chosen", 2U)]), new(7));
    static readonly PartitionRepairState _everything = new("b", PartitionRepairReason.ContentChanged, PartitionRepairScope.WholeObserver, null, new(8));

    KernelObserverState _result;
    KernelObserverState _legacy;
    previous_observer_state _previousRelease;
    BsonDocument _cleared;
    bool _hadElement;

    void Because()
    {
        var state = new KernelObserverState { Identifier = "observer", NextEventSequenceNumber = 43UL, PartitionRepairs = [_selected, _everything] };
        var document = state.ToMongoDB().ToBsonDocument();
        _result = BsonSerializer.Deserialize<ObserverState>(document).ToKernel();
        _previousRelease = BsonSerializer.Deserialize<previous_observer_state>(document);
        _cleared = (state with { PartitionRepairs = [] }).ToMongoDB().ToBsonDocument();

        _hadElement = document.Contains(Element);
        document.Remove(Element);
        _legacy = BsonSerializer.Deserialize<ObserverState>(document).ToKernel();
    }

    [Fact] void should_keep_the_partitions_in_order() => _result.PartitionRepairs.Select(_ => _.Partition.Value.ToString()).ShouldEqual(["a", "b"]);
    [Fact] void should_keep_the_reasons() => _result.PartitionRepairs.Select(_ => _.Reason).ShouldEqual([PartitionRepairReason.Requested, PartitionRepairReason.ContentChanged]);
    [Fact] void should_keep_the_scopes() => _result.PartitionRepairs.Select(_ => _.Scope).ShouldEqual([PartitionRepairScope.Partition, PartitionRepairScope.WholeObserver]);
    [Fact] void should_keep_the_requested_position() => _result.PartitionRepairs[0].Coverage.Through.ShouldEqual(_selected.Coverage.Through);
    [Fact] void should_keep_whether_other_counts_are_retained() => _result.PartitionRepairs[0].Coverage.RetainOtherCounts.ShouldBeTrue();
    [Fact] void should_keep_the_requested_event_types() => _result.PartitionRepairs[0].Coverage.EventTypes.ShouldEqual(_selected.Coverage.EventTypes);
    [Fact] void should_keep_a_request_for_everything() => _result.PartitionRepairs[1].Coverage.ShouldBeNull();
    [Fact] void should_keep_when_they_were_requested() => _result.PartitionRepairs.Select(_ => _.RequestedAt.Value).ShouldEqual([7UL, 8UL]);
    [Fact] void should_store_the_requests() => _hadElement.ShouldBeTrue();
    [Fact] void should_read_a_document_without_requests_as_none() => _legacy.PartitionRepairs.ShouldBeNull();
    [Fact] void should_not_store_an_empty_list() => _cleared.Contains(Element).ShouldBeFalse();
    [Fact] void should_let_a_previous_release_read_the_document() => _previousRelease.NextEventSequenceNumber.ShouldEqual(43UL);

    /// <summary>
    /// A document type of a release before the partition repairs were stored, under the same serializer conventions.
    /// </summary>
    class previous_observer_state
    {
        public ObserverId Id { get; set; }

        public ulong NextEventSequenceNumber { get; set; }
    }
}
