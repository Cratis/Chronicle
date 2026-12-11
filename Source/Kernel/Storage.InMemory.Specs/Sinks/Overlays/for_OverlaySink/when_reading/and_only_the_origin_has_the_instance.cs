// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_reading;

public class and_only_the_origin_has_the_instance : given.an_overlay_over_an_origin
{
    ExpandoObject? _instance;

    async Task Because() => _instance = await _overlay.FindOrDefault(KeyFor("a"));

    [Fact] void should_read_through_to_the_origin() => ((IDictionary<string, object?>)_instance!)["customerName"].ShouldEqual("first customer");
    [Fact] void should_not_copy_anything_by_reading() => _own.Collection.ShouldBeEmpty();
}
