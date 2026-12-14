// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SetInitialState;

public class when_performing_update_only_for_a_missing_instance : given.a_set_initial_state_step
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    async Task should_discard_without_seeding(bool rowExists, bool hasExplicitUninitializedMarker)
    {
        var stored = rowExists ? new ExpandoObject() : null;
        if (hasExplicitUninitializedMarker)
        {
            ((IDictionary<string, object?>)stored!)[WellKnownProperties.ReadModelInstanceInitialized] = false;
        }

        _sink.FindOrDefault(Arg.Any<Key>()).Returns(stored);
        var result = await _step.Perform(_projection, CreateContext(ProjectionOperationType.From | ProjectionOperationType.UpdateOnly));

        result.IsUnresolvable.ShouldBeTrue();
        result.NeedsInitialState.ShouldBeFalse();
        result.Changeset.HasChanges.ShouldBeFalse();
    }
}
