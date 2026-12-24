// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Projections.for_ProjectionFuturesStorage.when_stripping_a_future;

public class and_it_is_a_reference : given.a_storage_with_a_personal_future
{
    ProjectionFuture _reference;
    string _before;
    string _after;
    int _stripped;

    async Task Establish()
    {
        _reference = ReferenceTo(CreateFuture(20));
        await _storage.Save(_projectionId, _reference);
        _before = await Raw(_reference.Id);
    }

    async Task Because()
    {
        _stripped = await _storage.StripAndPark(_projectionId, _reference.Id, ParkReason.ChildPathNotFound, _parkedAt);
        _after = await Raw(_reference.Id);
    }

    [Fact] void should_report_nothing_stripped() => _stripped.ShouldEqual(0);
    [Fact] void should_leave_the_reference_untouched() => _after.ShouldEqual(_before);
}
