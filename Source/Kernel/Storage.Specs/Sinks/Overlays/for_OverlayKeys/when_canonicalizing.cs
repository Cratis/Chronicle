// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Sinks.Overlays.for_OverlayKeys;

public class when_canonicalizing : Specification
{
    [Fact] void should_use_the_invariant_text_of_a_simple_key() => OverlayKeys.DefaultText(new Key(42.5d, ArrayIndexers.NoIndexers)).ShouldEqual("42.5");
    [Fact] void should_use_the_text_of_a_guid_key() => OverlayKeys.DefaultText(new Key(Guid.Empty, ArrayIndexers.NoIndexers)).ShouldEqual(Guid.Empty.ToString());
    [Fact] void should_encode_a_composite_key_whatever_the_order_of_its_parts() => OverlayKeys.DefaultText(Composite(("b", 2), ("a", 1))).ShouldEqual(OverlayKeys.DefaultText(Composite(("a", 1), ("b", 2))));

    static Key Composite(params (string Name, object Value)[] parts)
    {
        var value = new ExpandoObject();
        foreach (var (name, part) in parts)
        {
            ((IDictionary<string, object?>)value)[name] = part;
        }

        return new(value, ArrayIndexers.NoIndexers);
    }
}
