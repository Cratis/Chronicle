// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class a_rehearsal : given.a_rehearsal_to_discard
{
    BranchDescriptor? _afterDiscard;
    BranchDescriptor _registeredAgain;

    async Task Because()
    {
        await Discard();
        _afterDiscard = await _catalog.Find(_scope);
        _registeredAgain = await _catalog.RegisterRehearsal(_scope.Rehearsal!, allowMerge: false);
    }

    [Fact] void should_remove_the_namespace() => _namespaceExists.ShouldBeFalse();
    [Fact] void should_only_remove_its_read_models() => _containers.Order().ShouldEqual(["orders", "orders~preview"]);
    [Fact] void should_remove_the_rehearsal_from_the_catalog() => _afterDiscard.ShouldBeNull();
    [Fact] void should_record_the_discard_once() => _appended.OfType<RehearsalDiscarded>().Single().Rehearsal.ShouldEqual(_scope.Rehearsal);
    [Fact] void should_register_again_without_reusing_the_old_merge_setting() => _registeredAgain.AllowMerge.ShouldBeFalse();
}
