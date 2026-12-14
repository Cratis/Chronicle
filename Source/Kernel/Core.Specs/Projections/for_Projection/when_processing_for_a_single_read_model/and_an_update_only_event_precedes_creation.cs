// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.for_Projection.when_processing_for_a_single_read_model;

public class and_an_update_only_event_precedes_creation : given.a_projection_grain_with_a_child_projection
{
    static readonly EventType _created = new("Created", EventTypeGeneration.First);
    IDictionary<string, object?> _result;

    void Establish()
    {
        const ProjectionOperationType updateOnly = ProjectionOperationType.From | ProjectionOperationType.UpdateOnly;
        _rootProjection.OperationTypes.Returns(new Dictionary<EventType, ProjectionOperationType>
        {
            [_eventType] = updateOnly,
            [_created] = ProjectionOperationType.From
        });
        _rootProjection.GetOperationTypeFor(_eventType).Returns(updateOnly);
        _rootProjection.GetOperationTypeFor(_created).Returns(ProjectionOperationType.From);
        _rootProjection.ChildProjections.Returns([]);
        ProjectRootWith(context =>
        {
            PropertyPath property = context.Event.Context.EventType == _created ? "name" : "payment";
            context.Changeset.Add(new PropertiesChanged<ExpandoObject>(new(), [new(property, null, "recorded")]));
        });
    }

    async Task Because()
    {
        var stateAfterMiss = await ProcessForSingleReadModel(_event);
        _result = await _grain.ProcessForSingleReadModel(EventStoreNamespaceName.Default, stateAfterMiss, [AppendedEvent.EmptyWithEventType(_created)]);
    }

    [Fact] void should_only_show_the_creation_in_the_snapshot() => _result.Keys.Where(key => key == "name" || key == "payment").ShouldContainOnly("name");
}
