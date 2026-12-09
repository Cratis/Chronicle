// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.when_reading;

[Collection(MongoDBCollection.Name)]
public class an_application_with_json_properties(MongoDBFixture fixture) : an_existing_application(fixture)
{
    Application? _application;

    async Task Because() => _application = await _storage.GetById(_original.Id);

    [Fact] void should_keep_all_property_values() => AssertOriginalProperties(_application!);
}
