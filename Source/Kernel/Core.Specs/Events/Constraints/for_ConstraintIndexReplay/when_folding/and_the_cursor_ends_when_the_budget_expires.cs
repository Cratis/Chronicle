// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Events.Constraints.for_ConstraintIndexReplay.when_folding;

public class and_the_cursor_ends_when_the_budget_expires : given.a_replay
{
    readonly CancellationTokenSource _budget = new();

    void Establish()
    {
        Event(0, "source", "Claimed", "value");
        var cursor = Substitute.For<IEventCursor>();
        cursor.Current.Returns(Array.Empty<AppendedEvent>());
        cursor.MoveNext().Returns(_ => Task.FromResult(true), _ =>
        {
            _budget.Cancel();
            return Task.FromResult(false);
        });
        _sequence.Configure().GetFromSequenceNumber(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamType?>(), Arg.Any<EventStreamId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>()).Returns(cursor);
        Start();
    }

    async Task Because() => _result = await _replay.Continue(cancellationToken: _budget.Token);

    void Destroy() => _budget.Dispose();

    [Fact] void should_not_report_completion() => _result.IsCompleted.ShouldBeFalse();
}
