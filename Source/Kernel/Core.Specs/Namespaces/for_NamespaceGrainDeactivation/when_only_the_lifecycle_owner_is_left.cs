// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Orleans.Core.Internal;

namespace Cratis.Chronicle.Namespaces.for_NamespaceGrainDeactivation;

public class when_only_the_lifecycle_owner_is_left : given.active_grains
{
    IGrainManagementExtension _owner;
    bool _drained;

    void Establish()
    {
        var id = GrainId.Create(NamespaceIncarnation.GrainTypeName, """{"EventStore":"store","Namespace":"tenant"}""");
        _owner = Substitute.For<IGrainManagementExtension>();
        _grainFactory.GetGrain<IGrainManagementExtension>(id).Returns(_owner);
        _management.GetDetailedGrainStatistics().Returns([new() { GrainId = id }]);
    }

    async Task Because() => _drained = await _deactivation.TryDrain("store", "tenant", _waitTimeout);

    [Fact] void should_allow_the_owner_to_continue_removal() => _drained.ShouldBeTrue();
    [Fact] async Task should_keep_the_owner_active() => await _owner.DidNotReceive().DeactivateOnIdle();
}
