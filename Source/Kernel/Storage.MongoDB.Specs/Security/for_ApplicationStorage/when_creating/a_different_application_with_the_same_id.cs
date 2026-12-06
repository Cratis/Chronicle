// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.when_creating;

[Collection(MongoDBCollection.Name)]
public class a_different_application_with_the_same_id(MongoDBFixture fixture) : an_existing_application(fixture)
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _storage.Create(ApplicationFromAddedEvent(_original.Id, "other-client")));

    [Fact] void should_fail_to_create_the_conflicting_application() => _error.ShouldBeOfExactType<MongoWriteException>();

    [Fact] Task should_keep_only_the_original_application() => AssertOnlyOriginalApplicationRemains();
}
