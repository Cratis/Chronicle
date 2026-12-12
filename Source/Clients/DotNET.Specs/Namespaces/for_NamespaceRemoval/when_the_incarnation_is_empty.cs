// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemoval;

public class when_the_incarnation_is_empty : given.a_namespace_removal
{
    async Task Because() => _error = await Catch.Exception(() => Remove(new NamespaceIncarnationId(Guid.Empty)));

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<ArgumentException>();
    [Fact] void should_not_call_the_kernel() => _namespaces.ReceivedCalls().ShouldBeEmpty();
}
