// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_RecursiveChildProjections;

public class when_two_recursive_children_own_the_same_event : given.two_projection_types
{
    IProjection _owner;

    void Establish()
    {
        var sibling = Substitute.For<IProjection>().ReleasingEventsAsStored();
        sibling.TargetReadModelSchema.Returns(_childSchema);
        sibling.OwnEventTypes.Returns([_childEvent]);
        _parent.ChildProjections.Returns([_child, sibling]);
    }

    void Because()
    {
        _result = RecursiveChildProjections.Of(_parent).ToArray();
        _owner = RecursiveChildProjections.OwnerOf(_parent, _childEvent.Id);
    }

    [Fact] void should_include_both_children() => _result.Length.ShouldEqual(2);
    [Fact] void should_use_the_first_child_projection() => _owner.ShouldEqual(_child);
}
