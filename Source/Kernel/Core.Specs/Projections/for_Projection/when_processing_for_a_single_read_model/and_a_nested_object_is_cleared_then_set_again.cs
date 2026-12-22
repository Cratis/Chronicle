// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.for_Projection.when_processing_for_a_single_read_model;

public class and_a_nested_object_is_cleared_then_set_again : given.a_projection_grain_with_a_child_projection
{
    ExpandoObject _cleared;
    ExpandoObject _setAgain;

    void Establish()
    {
        RootOperationType = ProjectionOperationType.From;
        _childProjection.Accepts(Arg.Any<EventType>()).Returns(false);
        ProjectRootWith(context =>
        {
            if (context.Event.Context.SequenceNumber == 2)
            {
                context.Changeset.ClearNested("details", ArrayIndexers.NoIndexers);
                return;
            }

            var details = new { value = context.Event.Context.SequenceNumber.Value }.AsExpandoObject();
            context.Changeset.Add(new PropertiesChanged<ExpandoObject>(context.Changeset.CurrentState, [new PropertyDifference("details", null, details)]));
        });
    }

    async Task Because()
    {
        var set = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_eventType, 1);
        var clear = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_eventType, 2);
        var setAgain = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_eventType, 3);
        _cleared = await ProcessForSingleReadModel(set, clear);
        _setAgain = await ProcessForSingleReadModel(set, clear, setAgain);
    }

    [Fact] void should_return_null_after_the_clear() => ((IDictionary<string, object?>)_cleared)["details"].ShouldBeNull();
    [Fact] void should_return_the_last_value_after_the_object_is_set_again() => new PropertyPath("details.value").GetValue(_setAgain, ArrayIndexers.NoIndexers).ShouldEqual(3UL);
}
