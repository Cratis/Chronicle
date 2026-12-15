// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class a_rehearsal : given.a_rehearsal_to_discard
{
    Exception? _error;
    BranchDescriptor? _afterDiscard;

    async Task Because()
    {
        _error = await Catch.Exception(() => Discard(dryRun: false));
        _afterDiscard = await _catalog.Find(_scope);
    }

    [Fact] void should_refuse_destructive_discard() => _error.ShouldBeOfExactType<NotSupportedException>();
    [Fact] void should_keep_the_namespace() => _namespaceExists.ShouldBeTrue();
    [Fact] void should_keep_the_read_models() => _containers.Order().ShouldEqual(["orders", "orders~preview", "orders~staging"]);
    [Fact] void should_keep_the_catalog_entry() => _afterDiscard.ShouldEqual(_registered);
    [Fact] void should_not_append_a_history_event() => _appended.Single().ShouldBeOfExactType<RehearsalRegistered>();
}
