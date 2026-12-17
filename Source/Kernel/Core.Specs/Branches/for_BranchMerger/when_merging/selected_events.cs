// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class selected_events : given.a_branch_merger
{
    static readonly EventSequenceId _auxiliary = "auxiliary";
    static readonly EventSequenceId _confirmed = "confirmed";
    static readonly EventSequenceId _discovered = "discovered";
    readonly List<EventSequenceId> _drained = [];
    EventSequenceId[] _drainedBeforeRead;
    bool _fenced;
    bool _listedWithoutFence;
    int _listings;
    int _merged;

    void Establish()
    {
        _catalog.BeginMerge(_scope).Returns(_ =>
        {
            _fenced = true;
            return _fence with { ConfirmedSequences = [_confirmed] };
        });
        _source.GetEventSequences().Returns(_ =>
        {
            _listedWithoutFence |= !_fenced;
            return _listings++ == 0
                ? new EventSequenceId[] { EventSequenceId.Log, EventSequenceId.System, EventSequenceId.Outbox, _auxiliary }
                : [EventSequenceId.Log, EventSequenceId.System, _auxiliary, _discovered];
        });
        _grainFactory.GetGrain<IEventSequence>(Arg.Any<string>(), Arg.Any<string>()).Returns(call =>
        {
            var key = EventSequenceKey.Parse(call.ArgAt<string>(0));
            if (key.Namespace != _scope.ScopedNamespace)
            {
                return _originSequence;
            }

            var sequence = Substitute.For<IEventSequence>();
            sequence.When(_ => _.DrainAppends()).Do(_ => _drained.Add(key.EventSequenceId));
            return sequence;
        });
        _sourceLog.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>()).Returns(_ =>
        {
            _drainedBeforeRead = [.. _drained];
            return CursorOver(_rehearsalEvents);
        });
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _rehearsalEvents.Add(EventFor("order-2", 1, Watermark(4)));
        _rehearsalEvents.Add(EventFor("order-3", 2, Watermark(4)));
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, [new EventSequenceNumber(0), new EventSequenceNumber(2)]);

    [Fact] void should_fence_the_source_before_listing_its_sequences() => _listedWithoutFence.ShouldBeFalse();

    [Fact] void should_drain_every_branched_writer_before_reading_even_for_a_selection() =>
        _drainedBeforeRead.ShouldContainOnly(EventSequenceId.Log, _auxiliary, _confirmed, _discovered);

    [Fact] void should_merge_only_the_selected_events() => _appended.SelectMany(_ => _).Select(_ => _.EventSourceId.Value).ShouldContainOnly("order-1", "order-3");
    [Fact] void should_report_how_many_were_merged() => _merged.ShouldEqual(2);
}
