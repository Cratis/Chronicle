// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage;

[Collection(MongoDBCollection.Name)]
public class when_writing_to_a_stripped_future(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    string _before;
    string _afterSaving;
    string _afterSavingReference;
    string _after;
    int _readmitted;
    int _converted;

    async Task Establish()
    {
        await _storage.StripAndPark(_projectionId, _future.Id, ParkReason.ChildPathNotFound, _parkedAt);
        _before = await Raw(_future.Id);
    }

    async Task Because()
    {
        await _storage.Save(_projectionId, _future);
        _afterSaving = await Raw(_future.Id);
        await _storage.Save(_projectionId, ReferenceTo(_future));
        _afterSavingReference = await Raw(_future.Id);
        _readmitted = await _storage.Readmit(_projectionId, [_future.Id], _later);
        _converted = await _storage.ConvertToReference(_projectionId, ReferenceTo(_future));
        _after = await Raw(_future.Id);
    }

    [Fact] void should_not_bring_the_content_back_when_saving() => _afterSaving.ShouldEqual(_before);
    [Fact] void should_not_bring_the_event_source_back_when_saving_a_reference() => _afterSavingReference.ShouldEqual(_before);
    [Fact] void should_not_readmit_it() => _readmitted.ShouldEqual(0);
    [Fact] void should_not_convert_it() => _converted.ShouldEqual(0);
    [Fact] void should_leave_it_untouched() => _after.ShouldEqual(_before);
}
