// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.for_InMemoryChanges;

public class when_clearing_a_nested_object
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_clear_the_target_on_the_root_or_child(bool insideChild)
    {
        var target = new { id = "child", details = new { value = "old" } }.AsExpandoObject();
        var otherChild = new { id = "other", details = new { value = "keep" } }.AsExpandoObject();
        var state = insideChild ? new { items = new[] { otherChild, target } }.AsExpandoObject() : target;
        var indexers = insideChild ? new ArrayIndexers([new("[items]", "id", "child")]) : ArrayIndexers.NoIndexers;
        var path = insideChild ? "[items].details" : "details";

        var result = InMemoryChanges.Apply(new Key("root", indexers), [new NestedCleared(path, indexers)], state);

        ((IDictionary<string, object?>)result.TryGetExistingPath(path, indexers)!)["details"].ShouldBeNull();
        if (insideChild)
        {
            var otherIndexers = new ArrayIndexers([new("[items]", "id", "other")]);
            new PropertyPath("[items].details.value").GetValue(result, otherIndexers).ShouldEqual("keep");
        }
    }

    [Fact]
    void should_not_create_a_missing_ancestor()
    {
        var state = new { name = "root" }.AsExpandoObject();

        var result = InMemoryChanges.Apply(new Key("root", ArrayIndexers.NoIndexers), [new NestedCleared("details.address", ArrayIndexers.NoIndexers)], state);

        ((IDictionary<string, object?>)result).ContainsKey("details").ShouldBeFalse();
    }
}
