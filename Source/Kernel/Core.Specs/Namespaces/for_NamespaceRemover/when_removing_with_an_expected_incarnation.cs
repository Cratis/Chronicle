// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_removing_with_an_expected_incarnation : given.a_namespace_remover
{
    readonly NamespaceIncarnationId _expected = NamespaceIncarnationId.New();

    void Establish() => _incarnations.SupportsLifecycle(_eventStore).Returns(true);

    Task Because() => _remover.Remove(_eventStore, _namespace, _expected);

    [Fact] async Task should_forward_it_to_the_lifecycle_owner() => await _incarnations.Received(1).Remove(_eventStore, _namespace, _expected);
}
