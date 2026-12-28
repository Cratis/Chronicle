// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Changes.for_Changeset.when_adding_changes;

public class and_child_added_then_a_nested_property_of_the_same_child_changed : given.a_changeset
{
    ExpandoObject _child;
    PropertiesChanged<ExpandoObject> _propertiesChanged;

    void Establish()
    {
        var employees = new PropertyPath("[employees]");
        var identifiedBy = new PropertyPath("id");
        _child = new ExpandoObject();
        ((IDictionary<string, object?>)_child)["id"] = "e1";
        _changeset.Add(new ChildAdded(_child, employees, identifiedBy, "e1", ArrayIndexers.NoIndexers));
        _propertiesChanged = new PropertiesChanged<ExpandoObject>(
            _initialState,
            [new PropertyDifference(new PropertyPath("[employees].address.name"), null, "Main street", new ArrayIndexers([new ArrayIndexer(employees, identifiedBy, "e1")]))]);
    }

    void Because() => _changeset.Add(_propertiesChanged);

    [Fact] void should_place_the_value_in_the_nested_object_of_the_child() => ((IDictionary<string, object?>)((IDictionary<string, object?>)_child)["address"]!)["name"].ShouldEqual("Main street");
    [Fact] void should_not_flatten_the_value_onto_the_child() => ((IDictionary<string, object?>)_child).ContainsKey("name").ShouldBeFalse();
}
