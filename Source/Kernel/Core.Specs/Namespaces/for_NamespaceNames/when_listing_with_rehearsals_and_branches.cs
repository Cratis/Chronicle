// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceNames;

public class when_listing_with_rehearsals_and_branches : Specification
{
    IStorage _storage;
    IEnumerable<NamespaceNames> _result;

    void Establish()
    {
        _storage = Substitute.For<IStorage>();
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Namespaces.GetAll().Returns(
        [
            new NamespaceState("tenant-a", DateTimeOffset.UtcNow),
            new NamespaceState(BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace, DateTimeOffset.UtcNow),
            new NamespaceState(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1").ScopedNamespace, DateTimeOffset.UtcNow)
        ]);
    }

    async Task Because() => _result = await NamespaceNames.AllNamespaces("some-store", _storage);

    [Fact] void should_only_list_namespaces_of_the_application() => _result.Select(_ => _.Name).ShouldContainOnly("tenant-a");
}
