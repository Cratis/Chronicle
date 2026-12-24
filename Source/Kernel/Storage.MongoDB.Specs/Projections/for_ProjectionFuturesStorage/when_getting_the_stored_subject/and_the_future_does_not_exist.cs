// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionFuturesStorage.when_getting_the_stored_subject;

[Collection(MongoDBCollection.Name)]
public class and_the_future_does_not_exist(MongoDBFixture fixture) : given.a_storage_with_a_personal_future(fixture)
{
    StoredFutureSubject? _subject;

    async Task Because() => _subject = await _storage.GetStoredSubject(_projectionId, ProjectionFutureId.New());

    [Fact] void should_return_nothing() => _subject.ShouldBeNull();
}
