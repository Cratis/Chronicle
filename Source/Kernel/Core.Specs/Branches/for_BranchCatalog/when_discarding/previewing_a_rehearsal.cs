// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class previewing_a_rehearsal : given.a_rehearsal_to_discard
{
    RehearsalDiscardTargets _preview;

    async Task Because() => _preview = await Discard(dryRun: true);

    [Fact] void should_list_the_scoped_namespace() => _preview.ScopedNamespace.ShouldEqual("tenant-a~staging");
    [Fact] void should_list_the_event_store_database() => _preview.EventStoreDatabase.ShouldEqual(_database);
    [Fact] void should_list_only_the_suffixed_read_models() => _preview.ReadModelContainers.ShouldEqual(["orders~staging"]);
    [Fact] void should_leave_the_namespace() => _namespaceExists.ShouldBeTrue();
    [Fact] void should_leave_the_read_models() => _containers.Order().ShouldEqual(["orders", "orders~preview", "orders~staging"]);
    [Fact] void should_leave_history_unchanged() => _appended.Single().ShouldBeOfExactType<RehearsalRegistered>();
    [Fact] async Task should_leave_the_catalog_entry() => (await _catalog.Find(_scope)).ShouldEqual(_registered);
}
