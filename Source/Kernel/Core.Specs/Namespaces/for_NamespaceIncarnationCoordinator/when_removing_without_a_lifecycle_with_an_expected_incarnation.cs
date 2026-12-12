// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_removing_without_a_lifecycle_with_an_expected_incarnation : given.a_coordinator
{
    Exception _error;

    void Establish() => _state = null!;

    async Task Because() => _error = await Catch.Exception(() => _coordinator.Remove(NamespaceIncarnationId.New()));

    [Fact] void should_report_the_missing_lifecycle() => (_error.GetType() == typeof(NamespaceIncarnationUnavailable) && ((NamespaceIncarnationUnavailable)_error).IsLifecycleNotFound).ShouldBeTrue();
    [Fact] void should_not_ensure_the_namespace() => _order.ShouldBeEmpty();
    [Fact] void should_not_write() => _writes.ShouldBeEmpty();
}
