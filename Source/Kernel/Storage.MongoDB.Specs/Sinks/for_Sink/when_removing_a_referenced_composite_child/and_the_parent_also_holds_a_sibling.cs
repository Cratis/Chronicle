// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_removing_a_referenced_composite_child;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_removing_a_referenced_composite_child;

[Collection(MongoDBCollection.Name)]
public class and_the_parent_also_holds_a_sibling(MongoDBFixture fixture) : Contract.and_the_parent_also_holds_a_sibling<MongoSinkHarness>
{
    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };
}
