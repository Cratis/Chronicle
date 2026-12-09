// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_binding_a_second_binding_onto_the_same_inbox : given.a_federation_registry
{
    Exception _error;

    async Task Establish() => await _registry.Bind(Binding("a"));

    async Task Because() => _error = await Catch.Exception(() => _registry.Bind(Binding("b") with { TargetNamespace = "default" }));

    [Fact] void should_refuse_the_duplicate_binding() => _error.ShouldBeOfExactType<InvalidFederationBinding>();
    [Fact] void should_not_append_a_second_binding() => _appended.Count.ShouldEqual(1);
}
