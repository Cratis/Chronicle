// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using ProtoBuf.Grpc;
using ClientRunningState = Cratis.Chronicle.Observation.ObserverRunningState;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting;

public class and_the_declared_former_id_is_disconnected_with_progress : given.a_detector_with_a_declared_former_id
{
    void Establish()
    {
        _former.RunningState = ObserverRunningState.Disconnected;
        _former.IsSubscribed = true;
        _services.Services.Observers.GetObserverInformation(Arg.Any<GetObserverInformationRequest>(), Arg.Any<CallContext>())
            .Returns(new ObserverInformation { IsSubscribed = false });
    }

    async Task Because() => _result = await _detector.Detect(_current);

    [Fact] void should_retain_disconnected_progress() => _result.ShouldContainOnly(new ArtifactIdentityDrift(ArtifactKind.Reactor, FormerId, CurrentId)
    {
        DeclaredRename = new(FormerSequence, new(12, 21, 8, ClientRunningState.Disconnected), FormerObserverSubscription.NotSubscribed, ObserverStartPolicy.FromSequenceStart)
    });
}
