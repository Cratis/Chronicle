// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;

namespace Cratis.Chronicle.Core.Specs.Patches.for_RebuildConstraintIndexesForUtcInstants.when_applying_up;

public class and_a_constraint_covers_a_date_time_property : given.a_rebuild_constraint_indexes_for_utc_instants_patch
{
    [Theory]
    [InlineData(DateTimePropertySchema)]
    [InlineData("""{"properties":{"bag":{"properties":{"values":{"type":"array","items":{"type":"string","format":"date-time-offset?"}}}}}}""")]
    [InlineData("""{"$defs":{"stamp":{"type":"string","format":"date-time?"}},"allOf":[{"properties":{"value":{"oneOf":[{"type":"string"},{"$ref":"#/$defs/stamp"}]}}}]}""")]
    public async Task should_reindex_only_the_affected_log_constraint(string dateTimeSchema)
    {
        var affected = new UniqueConstraintDefinition("unique-value", [new("recorded", ["value"])]);
        var unaffected = new UniqueConstraintDefinition("unique-code", [new("added", ["code"])]);
        _constraintsStorage.GetDefinitions().Returns(Task.FromResult<IEnumerable<IConstraintDefinition>>([affected, unaffected]));
        RegisterSchemas("recorded", PlainPropertySchema, dateTimeSchema);
        RegisterSchemas("added", PlainPropertySchema);

        await _patch.Up();

        await _jobsManager.Received(1).Start<IReindexConstraints, ReindexConstraintsRequest>(Arg.Is<ReindexConstraintsRequest>(_ =>
            _.EventSequenceId == EventSequenceId.Log && _.Changes.Count == 1 &&
            _.Changes.Any(change => change.Name == affected.Name && change.RequiresReindex && change.ChangeTypes.Contains(ConstraintChangeType.IndexedPropertiesChanged))));
    }
}
