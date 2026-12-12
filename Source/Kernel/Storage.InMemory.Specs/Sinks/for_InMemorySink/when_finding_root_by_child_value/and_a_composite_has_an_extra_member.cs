// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_finding_root_by_child_value.given;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_finding_root_by_child_value;

public class and_a_composite_has_an_extra_member : a_sink_with_children
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_resolve_a_root(bool storeExtraMember)
    {
        var smaller = new { number = 1 }.AsExpandoObject();
        var larger = new { number = 1, region = "north" }.AsExpandoObject();
        StoreChild("parent", storeExtraMember ? larger : smaller);

        var result = await _sink.TryFindRootKeyByChildValue("[children].childId", storeExtraMember ? smaller : larger);

        result.HasValue.ShouldBeFalse();
    }
}
