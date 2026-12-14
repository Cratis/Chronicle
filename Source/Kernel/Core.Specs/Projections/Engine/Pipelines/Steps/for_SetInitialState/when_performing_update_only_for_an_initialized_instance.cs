// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SetInitialState;

public class when_performing_update_only_for_an_initialized_instance : given.a_set_initial_state_step
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_continue_with_the_loaded_row(bool hasInitializedMarker)
    {
        // A row stored before the marker existed carries no marker and is visible, so it is a hit.
        var stored = new ExpandoObject();
        if (hasInitializedMarker)
        {
            ((IDictionary<string, object?>)stored)[WellKnownProperties.ReadModelInstanceInitialized] = true;
        }

        _sink.FindOrDefault(Arg.Any<Key>()).Returns(stored);
        var result = await _step.Perform(_projection, CreateContext(ProjectionOperationType.From | ProjectionOperationType.UpdateOnly));

        result.IsUnresolvable.ShouldBeFalse();
        Assert.Same(stored, result.Changeset.InitialState);
    }
}
