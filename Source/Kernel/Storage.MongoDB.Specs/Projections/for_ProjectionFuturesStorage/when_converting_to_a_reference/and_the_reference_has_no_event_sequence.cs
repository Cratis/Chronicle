// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.when_converting_to_a_reference;

[Collection(MongoDBCollection.Name)]
public class and_the_reference_has_no_event_sequence(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    string _before;
    string _after;
    Exception _error;

    async Task Establish() => _before = await Raw(_future.Id);

    async Task Because()
    {
        _error = await Catch.Exception(async () => await _storage.ConvertToReference(_projectionId, ReferenceTo(_future) with { EventSequenceId = null }));
        _after = await Raw(_future.Id);
    }

    [Fact] void should_refuse_it() => _error.ShouldBeOfExactType<ProjectionFutureReferenceHasNoEventSequence>();
    [Fact] void should_leave_the_stored_row_as_it_was() => _after.ShouldEqual(_before);
}
