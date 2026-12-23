// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage;

public class when_readmitting_a_reference_alongside_legacy_futures : given.a_storage_with_two_futures
{
    const string Sentinel = "fictional-protected-routing-value";
    static readonly EventSequenceId _eventSequenceId = new("fictional-inbox");
    ProjectionFuture _reference;
    ProjectionFuture[] _pending;
    string _raw;
    ProjectionFutureEntity _row;

    async Task Establish()
    {
        _reference = _future with
        {
            Id = ProjectionFutureId.New(),
            IsReference = true,
            EventSequenceId = _eventSequenceId,
            Event = _future.Event with { Context = _future.Event.Context with { SequenceNumber = 44, Subject = Sentinel } },
            ParentKey = new Key(Sentinel, ArrayIndexers.NoIndexers),
            CanonicalParentKey = Sentinel
        };
        await _storage.Save(_reference.ProjectionId, _reference);
        await _storage.Park(_reference.ProjectionId, _reference.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
    }

    async Task Because()
    {
        await _storage.Readmit(_reference.ProjectionId, [_reference.Id], _parkedAt);
        _pending = (await Reload().GetForProjection(_reference.ProjectionId)).ToArray();
        await using var context = CreateContext();
        var id = _reference.Id.Value.ToString();
        _row = await context.ProjectionFutures.AsNoTracking().SingleAsync(row => row.Id == id);
        _raw = _row.EventContentJson + _row.EventContextJson + _row.ParentKeyJson + _row.CanonicalParentKey;
    }

    [Fact] void should_not_persist_protected_routing_or_subject_values() => _raw.ShouldNotContain(Sentinel);
    [Fact] void should_not_persist_event_content() => _row.EventContentJson.ShouldNotContain("payload-of-the-first");
    [Fact] void should_not_hash_the_protected_key() => _row.ParentKeyHash.ShouldBeNull();
    [Fact] void should_restore_the_pending_reference() => _pending.Single(future => future.Id == _reference.Id).IsReference.ShouldBeTrue();
    [Fact] void should_restore_the_event_sequence_of_the_reference() => _pending.Single(future => future.Id == _reference.Id).EventSequenceId.ShouldEqual(_eventSequenceId);
    [Fact] void should_still_read_the_legacy_payload() => ((IDictionary<string, object?>)_pending.Single(future => future.Id == _future.Id).Event.Content)["name"]!.ToString().ShouldEqual("payload-of-the-first");
}
