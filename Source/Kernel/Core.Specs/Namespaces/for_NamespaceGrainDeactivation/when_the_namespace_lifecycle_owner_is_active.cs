// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Orleans.Core.Internal;

namespace Cratis.Chronicle.Namespaces.for_NamespaceGrainDeactivation;

public class when_the_namespace_lifecycle_owner_is_active : given.active_grains
{
    IGrainManagementExtension _lifecycleOwner;

    void Establish()
    {
        var ownerId = GrainId.Create(NamespaceIncarnation.GrainTypeName, """{"EventStore":"store","Namespace":"tenant"}""");
        _lifecycleOwner = Substitute.For<IGrainManagementExtension>();
        _grainFactory.GetGrain<IGrainManagementExtension>(ownerId).Returns(_lifecycleOwner);
        _management.GetDetailedGrainStatistics().Returns([.. _inventory, new() { GrainId = ownerId }]);
    }

    async Task Because() => await _deactivation.DeactivateGrainsOf("store", "tenant", waitUntilDeactivated: false);

    [Fact] async Task should_not_deactivate_the_owner_driving_the_removal() => await _lifecycleOwner.DidNotReceive().DeactivateOnIdle();
    [Fact] async Task should_deactivate_the_other_grains_of_the_namespace() => await _matchingGrain.Received(1).DeactivateOnIdle();
}
