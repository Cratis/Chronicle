// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Projections.Engine;

namespace Cratis.Chronicle.Projections.for_Projection.when_processing_for_a_single_read_model;

public class and_an_update_only_event_continues_state_without_a_marker : given.a_projection_grain_with_a_child_projection
{
    IDictionary<string, object?> _result;

    void Establish()
    {
        const ProjectionOperationType updateOnly = ProjectionOperationType.From | ProjectionOperationType.UpdateOnly;
        _rootProjection.OperationTypes.Returns(new Dictionary<EventType, ProjectionOperationType> { [_eventType] = updateOnly });
        _rootProjection.GetOperationTypeFor(_eventType).Returns(updateOnly);
        _rootProjection.ChildProjections.Returns([]);
        ProjectRootWith(context => context.Changeset.Add(new PropertiesChanged<ExpandoObject>(new(), [new("payment", null, "recorded")])));
    }

    async Task Because()
    {
        // State stored before the initialization marker existed carries no marker and is an existing row.
        var existing = new ExpandoObject();
        ((IDictionary<string, object?>)existing)["name"] = "existing";
        _result = await _grain.ProcessForSingleReadModel(EventStoreNamespaceName.Default, existing, [_event]);
    }

    [Fact] void should_apply_the_update() => _result["payment"].ShouldEqual("recorded");
}
