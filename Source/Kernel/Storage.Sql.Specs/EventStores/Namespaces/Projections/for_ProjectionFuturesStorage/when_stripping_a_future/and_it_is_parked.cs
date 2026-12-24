// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage.when_stripping_a_future;

public class and_it_is_parked : given.a_storage_with_a_personal_future
{
    static readonly ParkReason _reason = "fictional-reason";
    string _before;
    string _raw;
    string _rawAfterStrippingAgain;
    int _stripped;
    int _strippedAgain;
    int _pending;
    ParkedProjectionFuture _parked;

    async Task Establish()
    {
        await _storage.Park(_projectionId, _future.Id, ParkReason.RetryFailedAfterAge, _parkedAt);
        _before = await Raw(_future.Id);
    }

    async Task Because()
    {
        _stripped = await _storage.StripAndPark(_projectionId, _future.Id, _reason, _later);
        _raw = await Raw(_future.Id);
        _strippedAgain = await _storage.StripAndPark(_projectionId, _future.Id, ParkReason.PendingCapExceeded, _later.AddDays(1));
        _rawAfterStrippingAgain = await Raw(_future.Id);
        _pending = (await _storage.GetForProjection(_projectionId)).Count();
        _parked = (await _storage.GetParkedByIds(_projectionId, [_future.Id])).Single();
    }

    [Fact] void should_have_stored_the_person_before() => _before.ShouldContain(Person);
    [Fact] void should_have_stored_the_event_source_before() => _before.ShouldContain(Source);
    [Fact] void should_report_the_future_as_stripped() => _stripped.ShouldEqual(1);
    [Fact] void should_leave_nothing_about_the_person_in_the_stored_row() => _raw.ShouldNotContain(Person);
    [Fact] void should_leave_no_event_source_in_the_stored_row() => _raw.ShouldNotContain(Source);
    [Fact] void should_not_keep_the_hash_of_the_parent_key() => _raw.ShouldContain("ParentKeyHash=;");
    [Fact] void should_not_make_the_future_pending() => _pending.ShouldEqual(0);
    [Fact] void should_replace_the_reason() => _parked.Reason.ShouldEqual(_reason);
    [Fact] void should_keep_the_parked_time() => _parked.ParkedAt.ShouldEqual(_parkedAt);
    [Fact] void should_keep_the_sequence_number() => _parked.Future.Event.Context.SequenceNumber.ShouldEqual(new EventSequenceNumber(10));
    [Fact] void should_keep_the_event_type() => _parked.Future.Event.Context.EventType.Id.Value.ShouldEqual("ChildCreated");
    [Fact] void should_keep_the_created_time() => _parked.Future.Created.ShouldEqual(_created);
    [Fact] void should_report_nothing_stripped_the_second_time() => _strippedAgain.ShouldEqual(0);
    [Fact] void should_change_nothing_the_second_time() => _rawAfterStrippingAgain.ShouldEqual(_raw);
}
