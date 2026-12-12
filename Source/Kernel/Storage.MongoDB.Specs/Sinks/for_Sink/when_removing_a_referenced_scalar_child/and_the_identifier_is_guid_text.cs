// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_removing_a_referenced_scalar_child;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_removing_a_referenced_scalar_child;

[Collection(MongoDBCollection.Name)]
public class and_the_identifier_is_guid_text(MongoDBFixture fixture) : Contract.and_the_identifier_is_guid_text<MongoSinkHarness>
{
    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };
}
