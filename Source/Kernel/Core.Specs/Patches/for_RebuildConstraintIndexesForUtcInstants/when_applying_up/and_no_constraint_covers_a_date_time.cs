// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Events.Constraints;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexesForUtcInstants.when_applying_up;

public class and_no_constraint_covers_a_date_time : given.a_rebuild_constraint_indexes_for_utc_instants_patch
{
    [Theory]
    [InlineData(PlainPropertySchema)]
    [InlineData("""{"type":"object","properties":{"value":{"type":"string","format":"date"},"next":{"$ref":"#"}}}""")]
    public async Task should_not_reindex(string schema)
    {
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>(
            [new UniqueConstraintDefinition("unique-value", [new("recorded", ["value"])])]));
        RegisterSchemas("recorded", schema);

        await _patch.Up();

        await _jobsManager.DidNotReceive().Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Any<ReindexConstraintsRequest>());
    }
}
