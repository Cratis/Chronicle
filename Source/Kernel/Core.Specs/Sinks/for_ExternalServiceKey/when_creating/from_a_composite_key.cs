// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceKey.when_creating;

public class from_a_composite_key : Specification
{
    ExternalServiceKey _first;
    ExternalServiceKey _second;
    ExternalServiceKey _other;

    void Establish()
    {
    }

    void Because()
    {
        _first = ExternalServiceKey.From(new(Composite(("group", "staff"), ("member", "ada")), Properties.ArrayIndexers.NoIndexers));
        _second = ExternalServiceKey.From(new(Composite(("member", "ada"), ("group", "staff")), Properties.ArrayIndexers.NoIndexers));
        _other = ExternalServiceKey.From(new(Composite(("group", "staff"), ("member", "grace")), Properties.ArrayIndexers.NoIndexers));
    }

    static ExpandoObject Composite(params (string Name, string Value)[] parts)
    {
        var result = new ExpandoObject();
        foreach (var (name, value) in parts) ((IDictionary<string, object?>)result)[name] = value;
        return result;
    }

    [Fact] void should_be_composite() => _first.IsComposite.ShouldBeTrue();
    [Fact] void should_be_the_same_whatever_the_order_of_the_parts() => _first.Text.ShouldEqual(_second.Text);
    [Fact] void should_differ_between_instances() => _first.Text.ShouldNotEqual(_other.Text);
    [Fact] void should_find_a_part_regardless_of_casing()
    {
        _first.TryGetPart("GROUP", out var value).ShouldBeTrue();
        value.ShouldEqual("staff");
    }
}
