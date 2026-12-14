// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SetInitialState;

public class when_performing_update_only_for_an_initialized_instance : given.a_set_initial_state_step
{
    ExpandoObject _stored;
    ProjectionEventContext _result;

    void Establish()
    {
        _stored = new();
        ((IDictionary<string, object?>)_stored)[WellKnownProperties.ReadModelInstanceInitialized] = true;
        _sink.FindOrDefault(Arg.Any<Key>()).Returns(_stored);
    }

    async Task Because() => _result = await _step.Perform(_projection, CreateContext(ProjectionOperationType.From | ProjectionOperationType.UpdateOnly));

    [Fact] void should_continue_with_the_loaded_row() => Assert.Same(_stored, _result.Changeset.InitialState);
    [Fact] void should_not_discard_the_event() => _result.IsUnresolvable.ShouldBeFalse();
}
