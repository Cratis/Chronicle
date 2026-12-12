// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_a_root_by_composite_child_value;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_a_root_by_composite_child_value;

[Collection(MongoDBCollection.Name)]
public class and_the_parts_are_split_across_children(MongoDBFixture fixture) : Contract.and_the_parts_are_split_across_children<MongoSinkHarness>
{
    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };
}
