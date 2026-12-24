// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage.when_converting_to_a_reference;

public class and_the_future_is_pending : given.a_storage_with_a_personal_future
{
    string _before;
    string _raw;
    int _converted;
    int _convertedAgain;
    ProjectionFuture _pending;

    async Task Establish() => _before = await Raw(_future.Id);

    async Task Because()
    {
        _converted = await _storage.ConvertToReference(_projectionId, ReferenceTo(_future));
        _raw = await Raw(_future.Id);
        _convertedAgain = await _storage.ConvertToReference(_projectionId, ReferenceTo(_future));
        _pending = (await _storage.GetForProjection(_projectionId)).Single();
    }

    [Fact] void should_have_stored_the_content_before() => _before.ShouldContain(Person);
    [Fact] void should_report_the_future_as_converted() => _converted.ShouldEqual(1);
    [Fact] void should_report_nothing_converted_the_second_time() => _convertedAgain.ShouldEqual(0);
    [Fact] void should_leave_no_content_in_the_stored_row() => _raw.ShouldNotContain(Person);
    [Fact] void should_not_keep_the_hash_of_the_parent_key() => _raw.ShouldContain("ParentKeyHash=;");
    [Fact] void should_keep_it_pending_as_a_reference() => (_pending.IsReference, _pending.EventSequenceId).ShouldEqual((true, _eventSequenceId));
    [Fact] void should_keep_the_event_identity() => (_pending.Event.Context.SequenceNumber.Value, _pending.Event.Context.EventSourceId.Value).ShouldEqual((10ul, Source));
    [Fact] void should_keep_the_created_time() => _pending.Created.ShouldEqual(_created);
}
