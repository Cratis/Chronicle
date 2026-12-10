// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Namespaces.for_NamespaceGrainDeactivation;

public class when_requesting_deactivation : given.active_grains
{
    readonly TaskCompletionSource _acknowledged = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task _acknowledgements;

    void Establish()
    {
        _management.GetDetailedGrainStatistics().Returns(_inventory);
#pragma warning disable CA2012 // Configuring the substitute; the ValueTask is the stubbed call, not an operation to await
        _matchingGrain.DeactivateOnIdle().Returns(_ => new ValueTask(_acknowledged.Task));
#pragma warning restore CA2012
    }

    async Task Because() => _acknowledgements = await _deactivation.RequestDeactivationOf("store", "tenant", _waitTimeout);

    [Fact] async Task should_request_deactivation_of_the_matching_grain() => await _matchingGrain.Received(1).DeactivateOnIdle();
    [Fact] async Task should_not_request_deactivation_of_the_other_grain() => await _otherGrain.DidNotReceive().DeactivateOnIdle();
    [Fact] void should_leave_the_acknowledgements_pending() => _acknowledgements.IsCompleted.ShouldBeFalse();
}
