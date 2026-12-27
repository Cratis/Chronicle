// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Discovery;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

public class and_confirming_the_declared_rename_reaches_the_deadline_under_fail : given.an_event_store_with_a_declared_rename
{
    void Establish()
    {
        SetField("_identityDriftPolicy", ArtifactIdentityDriftPolicy.Fail);
        _servicesAccessor.Services.Observers.GetObserverInformation(Arg.Any<GetObserverInformationRequest>(), Arg.Any<CallContext>())
            .Returns(call => AwaitCancellation(call.Arg<CallContext>().CancellationToken));
    }

    [Fact]
    async Task should_warn_about_the_incomplete_check_but_still_refuse_the_rename()
    {
        var error = await Catch.Exception(() => _eventStore.RegisterAll().WaitAsync(TimeSpan.FromSeconds(15)));

        error.ShouldBeOfExactType<ArtifactIdentityDriftDetected>();
        _eventStore.Registration.IdentityDrift.Single().DeclaredRename!.Subscription.ShouldEqual(FormerObserverSubscription.Unknown);
        _diagnosticLogger.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(ILogger.Log) && Equals(_.GetArguments()[0], LogLevel.Warning)).ShouldEqual(2);
    }

    static async Task<ObserverInformation> AwaitCancellation(CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(12), cancellationToken);
        return new() { IsSubscribed = true };
    }
}
