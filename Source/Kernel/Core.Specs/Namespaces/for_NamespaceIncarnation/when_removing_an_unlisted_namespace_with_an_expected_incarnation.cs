// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnation;

public class when_removing_an_unlisted_namespace_with_an_expected_incarnation : given.an_owner
{
    Exception _error;

    void Establish() => _state = null!;

    async Task Because() => _error = await Catch.Exception(() => _owner.Remove(NamespaceIncarnationId.New()));

    [Fact] void should_report_the_missing_lifecycle() => (_error.GetType() == typeof(NamespaceIncarnationUnavailable) && ((NamespaceIncarnationUnavailable)_error).IsLifecycleNotFound).ShouldBeTrue();
    [Fact] void should_not_write() => _writes.ShouldBeEmpty();
}
