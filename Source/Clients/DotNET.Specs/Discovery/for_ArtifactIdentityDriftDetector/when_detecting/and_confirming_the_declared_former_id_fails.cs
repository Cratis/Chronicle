// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting;

public class and_confirming_the_declared_former_id_fails : given.a_detector_with_a_declared_former_id
{
    void Establish() => _services.Services.Observers.GetObserverInformation(Arg.Any<GetObserverInformationRequest>(), Arg.Any<CallContext>())
        .Returns(Task.FromException<ObserverInformation>(new KernelUnavailable()));

    async Task Because() => _result = await _detector.Detect(_current);

    [Fact] void should_keep_the_rename_without_claiming_to_know_whether_it_is_subscribed() =>
        _result.Single().DeclaredRename!.Subscription.ShouldEqual(FormerObserverSubscription.Unknown);
}
