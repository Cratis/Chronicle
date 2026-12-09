// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceGrainDeactivation;

public class when_deactivating : given.active_grains
{
    void Establish() => _management.GetDetailedGrainStatistics().Returns([.. _inventory, _inventory[0]]);

    async Task Because() => await _deactivation.DeactivateGrainsOf("store", "tenant", waitUntilDeactivated: false);

    [Fact] async Task should_deactivate_the_matching_grain_once() => await _matchingGrain.Received(1).DeactivateOnIdle();
    [Fact] async Task should_not_deactivate_the_other_grain() => await _otherGrain.DidNotReceive().DeactivateOnIdle();
}
