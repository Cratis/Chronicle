// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchScope;

public class when_finding_the_namespace_of_the_keys : Specification
{
    [Fact] void should_keep_main() => BranchScope.KeysNamespaceOf("tenant-a").Value.ShouldEqual("tenant-a");
    [Fact] void should_use_the_namespace_of_a_rehearsal() => BranchScope.KeysNamespaceOf(BranchScope.ForRehearsal("tenant-a", "Staging").ScopedNamespace).Value.ShouldEqual("tenant-a");
    [Fact] void should_use_the_namespace_of_a_branch_of_main() => BranchScope.KeysNamespaceOf(BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1").ScopedNamespace).Value.ShouldEqual("tenant-a");
    [Fact] void should_use_the_namespace_of_a_branch_of_a_rehearsal() => BranchScope.KeysNamespaceOf(BranchScope.ForBranch("tenant-a", "Staging", "run-1").ScopedNamespace).Value.ShouldEqual("tenant-a");
    [Fact] void should_keep_a_malformed_scoped_name() => BranchScope.KeysNamespaceOf("tenant-a~~").Value.ShouldEqual("tenant-a~~");
}
