// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_getting_the_last_handled_position;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_getting_the_last_handled_position;

[Collection(MongoDBCollection.Name)]
public class and_the_newer_write_was_made_in_a_bulk_window(MongoDBFixture fixture) : Contract.and_the_newer_write_was_made_in_a_bulk_window<MongoSinkHarness>
{
    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };
}
