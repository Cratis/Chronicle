// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_SnapshotSink;

public class when_main_creates_an_instance_after_the_fork : given.a_branch_of_main
{
    string? _inMain;
    string? _inBranch;
    IEnumerable<object?> _listedInBranch;

    async Task Because()
    {
        await ChangeMain("b", "placed", ForkPoint + 1);
        _inMain = await StatusIn(_main, "b");
        _inBranch = await StatusIn(_branch, "b");
        _listedInBranch = (await _branch.GetInstances(null, 0, 50, ReadModelInstanceVisibility.IncludeUninitialized)).Instances
            .Cast<IDictionary<string, object?>>()
            .Select(instance => instance["id"]);
    }

    [Fact] void should_create_it_in_main() => _inMain.ShouldEqual("placed");
    [Fact] void should_not_show_it_in_the_branch() => _inBranch.ShouldBeNull();
    [Fact] void should_not_list_it_in_the_branch() => _listedInBranch.ShouldContainOnly(["a"]);
}
