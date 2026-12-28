// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Projections.for_ProjectionDefinitionStorageProvider;

public class when_clearing_a_definition_with_claim_based_retirement : given.a_history_provider
{
    ProjectionDefinitionStorageProvider _claimBased;

    void Establish() => _claimBased = new(
        _storage,
        TimeProvider.System,
        Substitute.For<IReadModelSinkProvenance>(),
        Options.Create(new ChronicleOptions { Registration = new() { ClaimBasedRetirement = true } }));

    Task Because() => _claimBased.ClearStateAsync("projection", _grainId, _state);

    [Fact] void should_delete_the_definition_with_its_registrant() => _eventStoreStorage.Projections.Received(1).DeleteWithRegistrant(_firstDefinition.Identifier);
}
