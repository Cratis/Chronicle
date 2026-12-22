// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending;

public class and_the_event_is_appended_in_a_branch : given.an_event_sequence_storage
{
    static readonly BranchReference _branch = new("Simulation", "run-42");

    AppendedEvent _appended;
    AppendedEvent _readBack;
    AppendedEvent _readThroughACursor;

    async Task Because()
    {
        var appended = await _storage.AppendMany(
        [
            new EventToAppendToStorage(
                EventSequenceNumber.First,
                EventSourceType.Default,
                "source",
                EventStreamType.All,
                EventStreamId.Default,
                _eventType,
                CorrelationId.New(),
                [BranchProvenance.ForWatermark(41UL, DateTimeOffset.UnixEpoch), BranchProvenance.ForAppend(_branch, DateTimeOffset.UnixEpoch)],
                [],
                [],
                DateTimeOffset.UtcNow,
                new ExpandoObject(),
                EventHash.NotSet)
        ]);
        _appended = appended.GetResult().Single();
        _readBack = await _storage.GetEventAt(EventSequenceNumber.First);
        using var cursor = await _storage.GetFromSequenceNumber(EventSequenceNumber.First);
        await cursor.MoveNext();
        _readThroughACursor = cursor.Current.Single();
    }

    [Fact] void should_return_the_branch_when_appended() => _appended.Context.Branch.ShouldEqual(_branch);
    [Fact] void should_read_back_the_branch() => _readBack.Context.Branch.ShouldEqual(_branch);
    [Fact] void should_read_the_branch_through_a_cursor() => _readThroughACursor.Context.Branch.ShouldEqual(_branch);
}
