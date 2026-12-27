// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_children;

public class and_an_unidentified_child_is_added_to_an_existing_parent : given.a_changeset_with_two_parents
{
    ChildAdded _added;

    void Because()
    {
        _changeset.AddChild<ExpandoObject>(_childrenProperty, PropertyPath.NotSet, "event", [], new([.. ChildOf("p2", "event").All.Take(1), new(_childrenProperty, PropertyPath.NotSet, "event")]));
        _added = _changeset.Changes.OfType<ChildAdded>().Single();
    }

    [Fact] void should_address_it_by_its_index_below_its_parent() => string.Join(',', _added.ArrayIndexers.All.Select(_ => $"{_.ArrayProperty}={_.Identifier}")).ShouldEqual("[parents]=p2,[parents].[children]=0");
}
