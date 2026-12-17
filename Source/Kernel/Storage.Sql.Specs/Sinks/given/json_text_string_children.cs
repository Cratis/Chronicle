// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Storage.Sql.Sinks.given;

public class json_text_string_children : Specification
{
    protected const string FirstKey = """{"a":1,"b":2}""";
    protected const string SecondKey = """{"b":2,"a":1}""";
    protected IList<object?> _children;
    protected ExpandoObject _first;
    protected ExpandoObject _second;

    void Establish()
    {
        _first = Child(FirstKey);
        _second = Child(SecondKey);
        _children = new List<object?> { _first, _second };
    }

    protected static ExpandoObject Child(string id, string name = "original")
    {
        dynamic child = new ExpandoObject();
        child.id = id;
        child.name = name;
        return child;
    }

    protected static object? NameOf(ExpandoObject child) => ((IDictionary<string, object?>)child)["name"];
}
