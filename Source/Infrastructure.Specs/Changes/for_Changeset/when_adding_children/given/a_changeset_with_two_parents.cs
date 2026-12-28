// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_children.given;

public class a_changeset_with_two_parents : Specification
{
    protected static readonly PropertyPath _parentsProperty = new("[parents]");
    protected static readonly PropertyPath _childrenProperty = new("[parents].[children]");
    protected static readonly PropertyPath _grandchildrenProperty = new("[parents].[children].[grandchildren]");
    protected static readonly PropertyPath _idProperty = new("id");
    protected static readonly PropertyPath _nameProperty = new("[parents].[children].[grandchildren].name");

    protected Changeset<object, ExpandoObject> _changeset;

    void Establish()
    {
        var initialState = new ExpandoObject();
        ((IDictionary<string, object?>)initialState)["parents"] = new List<object>
        {
            ParentWithoutChildren("p1"),
            ParentWithoutChildren("p2")
        };
        _changeset = new Changeset<object, ExpandoObject>(Substitute.For<IObjectComparer>(), new object(), initialState);
    }

    protected static ArrayIndexers ChildOf(string parent, string child) =>
        new([new ArrayIndexer(_parentsProperty, _idProperty, parent), new ArrayIndexer(_childrenProperty, _idProperty, child)]);

    protected static ArrayIndexers GrandchildOf(string parent, string child, string grandchild) =>
        new([.. ChildOf(parent, child).All, new ArrayIndexer(_grandchildrenProperty, _idProperty, grandchild)]);

    protected static ArrayIndexers UnidentifiedGrandchildOf(string parent, string child) =>
        new([.. ChildOf(parent, child).All, new ArrayIndexer(_grandchildrenProperty, PropertyPath.NotSet, "event")]);

    protected static PropertyMapper<object, ExpandoObject> SetName(string name) => (_, target, indexers) =>
    {
        _nameProperty.SetValue(target, name, indexers);
        return new PropertyDifference(_nameProperty, null, name, indexers);
    };

    protected static IEnumerable<IDictionary<string, object?>> GrandchildrenIn(ChildAdded childAdded) =>
        ((IDictionary<string, object?>)childAdded.Child).TryGetValue("grandchildren", out var grandchildren)
            ? ((IEnumerable<object>)grandchildren!).Cast<IDictionary<string, object?>>()
            : [];

    static ExpandoObject ParentWithoutChildren(string id)
    {
        var parent = new ExpandoObject();
        ((IDictionary<string, object?>)parent)["id"] = id;
        ((IDictionary<string, object?>)parent)["children"] = new List<object>();
        return parent;
    }
}
