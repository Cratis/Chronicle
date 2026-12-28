// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_removing;

public class and_claim_based_retirement_is_on : given.a_manager_with_an_orphaned_projection
{
    protected override ChronicleOptions CreateOptions() => new() { Registration = new() { ClaimBasedRetirement = true } };

    async Task Because() => await _grain.Remove(_definition.Identifier);

    [Fact] async Task should_delete_the_definition_with_its_registrant() => await _eventStoreStorage.Projections.Received(1).DeleteWithRegistrant(_definition.Identifier);
}
