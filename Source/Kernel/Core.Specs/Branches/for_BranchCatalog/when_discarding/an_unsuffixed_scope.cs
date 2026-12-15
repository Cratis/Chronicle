// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class an_unsuffixed_scope : given.a_rehearsal_to_discard
{
    Exception? _error;

    async Task Because()
    {
        var scope = new BranchScope("tenant-a", new RehearsalName(string.Empty), BranchSuffix.None);
        _error = await Catch.Exception(() => _remover.DiscardRehearsal("shop", scope, [], dryRun: false));
    }

    [Fact] void should_refuse_to_discard() => _error.ShouldBeOfExactType<UnsafeRehearsalDiscardTarget>();
    [Fact] void should_not_attempt_to_delete_namespace_data() => _namespaceRemover.DidNotReceiveWithAnyArgs().RemoveRehearsal(default!, default!);
    [Fact] void should_keep_the_production_container() => _containers.ShouldContain("orders");
}
