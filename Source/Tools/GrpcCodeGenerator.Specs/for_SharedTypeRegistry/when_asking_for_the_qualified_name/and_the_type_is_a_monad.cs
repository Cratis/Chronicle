// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Tools.GrpcCodeGenerator.for_SharedTypeRegistry.when_asking_for_the_qualified_name;

[Collection(SharedTypeRegistryCollection.Name)]
public class and_the_type_is_a_monad : given.a_configured_registry
{
    string? _qualifiedName;

    void Establish() => SharedTypeRegistry.Configure(2, "Cratis.Monads.Contracts");

    void Because() => _qualifiedName = SharedTypeRegistry.QualifiedNameFor(typeof(Cratis.Monads.Catch));

    [Fact] void should_not_mirror_the_monad_as_a_contract_type() => _qualifiedName.ShouldBeNull();
}
