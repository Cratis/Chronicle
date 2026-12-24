// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.when_stripping_a_future;

[Collection(MongoDBCollection.Name)]
public class and_it_is_a_reference(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    Concepts.Projections.ProjectionFuture _reference;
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
