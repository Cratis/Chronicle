// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Namespaces.for_NamespaceDataLocation;

public class when_resolving_physical_names : Specification
{
    [Theory]
    [InlineData("Mixed,Case", null, "Mixed,Case")]
    [InlineData("Tenant", "Tenant~#4", "Tenant~#4")]
    public void should_resolve_the_persisted_location_or_preserve_the_legacy_name(string name, string? storageName, string expected) =>
        NamespaceDataLocation.Resolve(new NamespaceLifecycle(name, Concepts.NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch) { StorageName = storageName })
            .Value.ShouldEqual(expected);

    [Fact] void should_build_an_invariant_candidate() => NamespaceDataLocation.Candidate("Mixed,Case", 42).Value.ShouldEqual("Mixed,Case~#42");
}
