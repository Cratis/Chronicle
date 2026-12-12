// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemoval;

public class when_removing_a_pinned_incarnation : given.a_namespace_removal
{
    readonly NamespaceIncarnationId _incarnation = new(Guid.NewGuid());

    async Task Because() => _error = await Catch.Exception(() => Remove(_incarnation));

    [Fact] void should_succeed() => _error.ShouldBeNull();
    [Fact] void should_send_the_incarnation() => _request.Incarnation.ShouldEqual(_incarnation.Value);
    [Fact] void should_send_the_store_and_namespace() => (_request.EventStore, _request.Namespace).ShouldEqual(("store", "tenant"));
}
