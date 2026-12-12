// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemoval;

public class when_the_kernel_does_not_advertise_incarnation_removal : given.a_namespace_removal
{
    void Establish() => _capabilityAdvertised = false;

    async Task Because() => _error = await Catch.Exception(() => Remove(new NamespaceIncarnationId(Guid.NewGuid())));

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<NamespaceBindingsNotSupported>();
    [Fact] void should_not_call_the_kernel() => _namespaces.ReceivedCalls().ShouldBeEmpty();
}
