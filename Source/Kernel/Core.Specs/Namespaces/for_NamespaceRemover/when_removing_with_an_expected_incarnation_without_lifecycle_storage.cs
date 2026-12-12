// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_removing_with_an_expected_incarnation_without_lifecycle_storage : given.a_namespace_remover
{
    Exception _error;

    void Establish() => _incarnations.SupportsLifecycle(_eventStore).Returns(false);

    async Task Because() => _error = await Catch.Exception(() => _remover.Remove(_eventStore, _namespace, NamespaceIncarnationId.New()));

    [Fact] void should_report_that_fencing_is_unavailable() => _error.ShouldBeOfExactType<NamespaceIncarnationUnavailable>();
    [Fact] async Task should_not_forget_the_namespace() => await _namespaces.DidNotReceive().Forget(_namespace);
    [Fact] async Task should_not_drop_the_data() => await _eventStoreStorage.DidNotReceive().DropNamespace(_namespace);
    [Fact] async Task should_not_delete_the_listing() => await _namespaceRecords.DidNotReceive().Delete(_namespace);
}
