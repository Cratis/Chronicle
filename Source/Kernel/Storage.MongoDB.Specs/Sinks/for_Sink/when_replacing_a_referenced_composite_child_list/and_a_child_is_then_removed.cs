// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_replacing_a_referenced_composite_child_list;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_replacing_a_referenced_composite_child_list;

[Collection(MongoDBCollection.Name)]
public class and_a_child_is_then_removed(MongoDBFixture fixture) : Contract.and_a_child_is_then_removed<MongoSinkHarness>
{
    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };
}
