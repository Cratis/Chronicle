// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.when_getting_the_stored_subject;

[Collection(MongoDBCollection.Name)]
public class of_a_reference(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    StoredFutureSubject? _subject;

    async Task Establish() => await _storage.Save(_projectionId, ReferenceTo(_future));

    async Task Because() => _subject = await _storage.GetStoredSubject(_projectionId, _future.Id);

    [Fact] void should_return_only_the_event_source() => _subject.ShouldEqual(new StoredFutureSubject(null, Source, false));
}
