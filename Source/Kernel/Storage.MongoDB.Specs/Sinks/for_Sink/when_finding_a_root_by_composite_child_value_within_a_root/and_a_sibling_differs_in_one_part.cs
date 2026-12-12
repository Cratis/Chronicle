// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_a_root_by_composite_child_value_within_a_root;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_a_root_by_composite_child_value_within_a_root;

[Collection(MongoDBCollection.Name)]
public class and_a_sibling_differs_in_one_part(MongoDBFixture fixture) : Contract.and_a_sibling_differs_in_one_part<MongoSinkHarness>
{
    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };
}
