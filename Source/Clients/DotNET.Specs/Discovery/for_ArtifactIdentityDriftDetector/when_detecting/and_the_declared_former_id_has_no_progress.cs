// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting;

public class and_the_declared_former_id_has_no_progress : given.a_detector_with_a_declared_former_id
{
    void Establish()
    {
        _former.RunningState = Contracts.Observation.ObserverRunningState.Unknown;
        _former.NextEventSequenceNumber = 0;
        _former.LastHandledEventSequenceNumber = ulong.MaxValue;
        _former.TailEventSequenceNumber = ulong.MaxValue;
        _former.HandledEventCount = 0;
        Declare(typeof(SendOnlyNewNotifications));
    }

    async Task Because() => _result = await _detector.Detect(_current);

    [Fact] void should_not_report_placeholder_progress() => _result.ShouldContainOnly(new ArtifactIdentityDrift(ArtifactKind.Reactor, FormerId, CurrentId)
    {
        DeclaredRename = new(FormerSequence, null, FormerObserverSubscription.NotSubscribed, ObserverStartPolicy.AfterTail)
    });
}
