// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_finding_root_by_child_value.given;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_finding_root_by_child_value;

public class and_the_child_key_is_looked_up_with_another_representation : a_sink_with_children
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task should_not_match_a_composite_with_a_scalar(bool useJson, bool storeComposite)
    {
        var composite = new { number = 1 }.AsExpandoObject();
        var scalar = useJson ? """{"number":1}""" : typeof(ExpandoObject).FullName!;
        StoreChild("parent", storeComposite ? composite : scalar);

        var result = await _sink.TryFindRootKeyByChildValue("[children].childId", storeComposite ? scalar : composite);

        result.HasValue.ShouldBeFalse();
    }
}
