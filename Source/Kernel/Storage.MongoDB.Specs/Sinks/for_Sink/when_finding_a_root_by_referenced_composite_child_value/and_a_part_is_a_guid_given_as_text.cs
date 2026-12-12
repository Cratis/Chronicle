// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_a_root_by_referenced_composite_child_value;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_a_root_by_referenced_composite_child_value;

[Collection(MongoDBCollection.Name)]
public class and_a_part_is_a_guid_given_as_text(MongoDBFixture fixture) : Contract.and_a_part_is_a_guid_given_as_text<MongoSinkHarness>
{
    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };
}
