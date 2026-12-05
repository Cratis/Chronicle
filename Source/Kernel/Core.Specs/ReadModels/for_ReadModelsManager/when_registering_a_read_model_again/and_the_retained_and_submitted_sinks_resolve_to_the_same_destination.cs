// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering_a_read_model_again;

public class and_the_retained_and_submitted_sinks_resolve_to_the_same_destination : given_named_sinks
{
    static readonly ReadModelDefinition _retained = Orders();
    static readonly ReadModelDefinition _submitted = Orders("reporting");
    static readonly ReadModelDefinition _sameDestination = _submitted with { Identifier = "other-orders" };

    protected override SinksOptions Sinks => new() { ReadModels = "reporting", Configurations = base.Sinks.Configurations };

    void Establish() => _readModelsStorage.FindOrDefault(_retained.Identifier).Returns(_retained);

    Task Because() => _manager.Register([_submitted, _sameDestination]);

    [Fact] async Task should_check_the_destination_once_in_the_default_namespace() =>
        await _provenance.Received(1).EnsureReadable(_eventStore, EventStoreNamespaceName.Default, Arg.Any<ReadModelDefinition>());
    [Fact] async Task should_check_the_destination_once_in_the_unset_namespace() =>
        await _provenance.Received(1).EnsureReadable(_eventStore, EventStoreNamespaceName.NotSet, Arg.Any<ReadModelDefinition>());
    [Fact] async Task should_read_the_retained_definition_once() => await _readModelsStorage.Received(1).FindOrDefault(_retained.Identifier);
    [Fact] async Task should_not_query_existence_separately() => await _readModelsStorage.DidNotReceive().Has(Arg.Any<ReadModelIdentifier>());
    [Fact] async Task should_not_read_the_retained_definition_a_second_way() => await _readModelsStorage.DidNotReceive().Get(Arg.Any<ReadModelIdentifier>());
}
