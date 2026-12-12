// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemoval;

public class when_the_kernel_advertises_incarnation_removal : given.a_namespace_removal
{
    readonly NamespaceIncarnationId _expected = new(Guid.NewGuid());

    async Task Because() => _error = await Catch.Exception(() => Remove(_expected));

    [Fact] void should_succeed() => _error.ShouldBeNull();
    [Fact] void should_send_the_expected_incarnation() => _request.ExpectedIncarnation.ShouldEqual(_expected.Value);
    [Fact] void should_send_the_store_and_namespace() => (_request.EventStore, _request.Namespace).ShouldEqual(("store", "tenant"));
}
