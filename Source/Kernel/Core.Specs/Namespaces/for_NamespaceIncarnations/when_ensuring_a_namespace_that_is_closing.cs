// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnations;

public class when_ensuring_a_namespace_that_is_closing : given.incarnation_routing
{
    Exception _error;

    void Establish() => _state = NamespaceLifecycle.Open(_namespace, new NamespaceIncarnationId(Guid.NewGuid()), DateTimeOffset.UtcNow).BeginRemoval(Guid.NewGuid(), DateTimeOffset.UtcNow);

    async Task Because() => _error = await Catch.Exception(() => _routing.Ensure(_eventStore, _namespace));

    [Fact] void should_refuse_it_as_closing() => _error.ShouldBeOfExactType<NamespaceClosing>();

    [Fact] async Task should_not_wait_for_the_owner_that_is_removing_it() => await _owner.DidNotReceive().Ensure(_namespace);
}
