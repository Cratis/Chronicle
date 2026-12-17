// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchStorageRemover.when_removing;

public class and_removing_the_event_store_data_fails : given.a_branch_storage_remover
{
    Exception? _error;

    void Establish() => _namespaceRemover.Remove("shop", _scope.ScopedNamespace).Returns(Task.FromException(new InvalidOperationException("storage unavailable")));

    async Task Because() => _error = await Catch.Exception(() => _remover.Remove("shop", _scope));

    [Fact] void should_report_the_failed_removal() => _error.ShouldBeOfExactType<BranchStorageRemovalFailed>();
    [Fact] Task should_still_remove_orders() => _sink.Received(1).Remove(_orders);
    [Fact] Task should_still_remove_customers() => _sink.Received(1).Remove(_customers);
    [Fact] async Task should_leave_removal_pending() => (await _catalog.Get(_rehearsal.Name, _rehearsal.Id)).ShouldEqual(_rehearsal);
}
