// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemoval;

public class when_removing_without_an_expected_incarnation : given.a_namespace_removal
{
    void Establish() => _capabilityAdvertised = false;

    async Task Because() => _error = await Catch.Exception(() => Remove(null));

    [Fact] void should_succeed_without_the_capability() => _error.ShouldBeNull();
    [Fact] void should_send_no_expected_incarnation() => _request.ExpectedIncarnation.ShouldBeNull();
}
