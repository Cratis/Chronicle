// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSequences.Branches;
using Cratis.Chronicle.Storage.Identities;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequenceStorage.given;

/// <summary>
/// Main's event log has <c language="text">0: a</c> and <c language="text">1: b</c>; the branch forked there, at
/// <see cref="ForkPoint"/>. Main then appended <c language="text">2: z</c>, which the branch must not see. The branch
/// appended <c language="text">2: a</c> and <c language="text">3: c</c>, numbered after the fork point.
/// </summary>
public class a_branch_of_an_event_log : Specification
{
    protected const ulong ForkPoint = 1UL;
    protected static readonly EventType _placed = new("placed", EventTypeGeneration.First);
    protected EventSequenceStorage _origin;
    protected EventSequenceStorage _own;
    protected EventSequenceNumber? _forkPoint;
    protected BranchEventSequenceStorage _branch;

    async Task Establish()
    {
        var identities = Substitute.For<IIdentityStorage>();
        identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _origin = new("store", "tenant-a", EventSequenceId.Log, identities);
        _own = new("store", "tenant-a~main~aaaaaaaaaa", EventSequenceId.Log, identities);
        _forkPoint = ForkPoint;
        _branch = new(_own, _origin, () => Task.FromResult<EventSequenceNumber?>(_forkPoint));
        await _origin.AppendMany([Event(0, "a"), Event(1, "b"), Event(2, "z")]);
        await _own.AppendMany([Event(2, "a"), Event(3, "c")]);
    }

    protected static async Task<IReadOnlyList<AppendedEvent>> ReadAll(IEventCursor cursor)
    {
        using (cursor)
        {
            var events = new List<AppendedEvent>();
            while (await cursor.MoveNext())
            {
                events.AddRange(cursor.Current);
            }

            return events;
        }
    }

    protected static string Describe(AppendedEvent @event) => $"{@event.Context.SequenceNumber.Value}: {@event.Context.EventSourceId.Value}";

    static EventToAppendToStorage Event(ulong sequenceNumber, string eventSourceId) => new(
        sequenceNumber,
        EventSourceType.Default,
        eventSourceId,
        EventStreamType.All,
        EventStreamId.Default,
        _placed,
        CorrelationId.New(),
        [],
        [],
        [],
        DateTimeOffset.UtcNow,
        new ExpandoObject(),
        EventHash.NotSet,
        new Subject(eventSourceId));
}
