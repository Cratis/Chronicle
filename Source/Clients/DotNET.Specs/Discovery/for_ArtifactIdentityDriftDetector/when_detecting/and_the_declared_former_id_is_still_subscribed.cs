// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;
using ClientRunningState = Cratis.Chronicle.Observation.ObserverRunningState;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting;

public class and_the_declared_former_id_is_still_subscribed : given.a_detector_with_a_declared_former_id
{
    void Establish()
    {
        _former.IsSubscribed = false;
        _services.Services.Observers.GetObserverInformation(Arg.Any<GetObserverInformationRequest>(), Arg.Any<CallContext>())
            .Returns(new ObserverInformation { IsSubscribed = true });
    }

    async Task Because() => _result = await _detector.Detect(_current);

    [Fact] void should_report_the_declared_rename() => _result.ShouldContainOnly(new ArtifactIdentityDrift(ArtifactKind.Reactor, FormerId, CurrentId)
    {
        DeclaredRename = new(FormerSequence, new(12, 21, 8, ClientRunningState.Active), FormerObserverSubscription.Subscribed, ObserverStartPolicy.FromSequenceStart)
    });
    [Fact] void should_confirm_the_subscription_on_the_former_sequence() => _services.Services.Observers.Received(1).GetObserverInformation(
        Arg.Is<GetObserverInformationRequest>(_ => _.ObserverId == FormerId && _.EventSequenceId == FormerSequence && _.Namespace == "default"), Arg.Any<CallContext>());
    [Fact] void should_warn() => LoggedAt(_logger, LogLevel.Warning).ShouldBeTrue();
}
