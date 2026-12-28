// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.for_RecursiveChildProjections;

public class when_a_rebuilt_projection_has_a_different_child_schema : given.two_projection_types
{
    IProjection _rebuilt;
    IProjection _originalOwner;
    IProjection _rebuiltOwner;

    void Establish()
    {
        var id = new ProjectionId("feature");
        _parent.Identifier.Returns(id);
        _rebuilt = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _rebuilt.Identifier.Returns(id);
        _rebuilt.TargetReadModelSchema.Returns(_parentSchema);
        _rebuilt.OwnEventTypes.Returns([_parentEvent]);
        var child = Substitute.For<IProjection>().ReleasingEventsAsStored();
        var schema = JsonSchema.FromJson(_childSchema.ToJson());
        schema.Properties["id"].Type = JsonObjectType.Integer;
        child.TargetReadModelSchema.Returns(schema);
        child.OwnEventTypes.Returns([_childEvent]);
        _rebuilt.ChildProjections.Returns([child]);
    }

    void Because()
    {
        _originalOwner = RecursiveChildProjections.OwnerOf(_parent, _childEvent.Id);
        _rebuiltOwner = RecursiveChildProjections.OwnerOf(_rebuilt, _childEvent.Id);
    }

    [Fact] void should_match_the_original_child() => _originalOwner.ShouldEqual(_child);
    [Fact] void should_not_match_the_rebuilt_child() => _rebuiltOwner.ShouldEqual(_rebuilt);
}
