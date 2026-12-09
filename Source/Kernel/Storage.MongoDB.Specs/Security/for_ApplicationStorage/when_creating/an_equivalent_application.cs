// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.when_creating;

[Collection(MongoDBCollection.Name)]
public class an_equivalent_application(MongoDBFixture fixture) : an_existing_application(fixture)
{
    async Task Because() => await _storage.Create(ApplicationFromAddedEvent(_original.Id, _original.ClientId));

    [Fact] Task should_keep_only_the_original_application() => AssertOnlyOriginalApplicationRemains();
}
