// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Discovery;
using Cratis.Chronicle.Observation.for_ObserverStartPacer.given;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.for_EventStore.when_registering_all;

public class and_confirming_the_declared_rename_reaches_the_deadline_under_fail : given.an_event_store_with_a_declared_rename
{
    static readonly TimeSpan _specTimeout = TimeSpan.FromSeconds(10);

    readonly StartClock _clock = new();
    readonly TaskCompletionSource _confirming = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public and_confirming_the_declared_rename_reaches_the_deadline_under_fail() => _driftClock = _clock;

    void Establish()
    {
        SetField("_identityDriftPolicy", ArtifactIdentityDriftPolicy.Fail);
        _servicesAccessor.Services.Observers.GetObserverInformation(Arg.Any<GetObserverInformationRequest>(), Arg.Any<CallContext>())
            .Returns(ConfirmUntilCancelled);
    }

    async Task Because()
    {
        var registering = _eventStore.RegisterAll();
        await _confirming.Task.WaitAsync(_specTimeout, TimeProvider.System);
        _clock.Advance(TimeSpan.FromSeconds(5));
        _exception = await Catch.Exception(() => registering.WaitAsync(_specTimeout, TimeProvider.System));
    }

    [Fact] void should_refuse_the_rename() => _exception.ShouldBeOfExactType<ArtifactIdentityDriftDetected>();
    [Fact] void should_retain_the_rename_with_unknown_subscription() => _eventStore.Registration.IdentityDrift.Single().DeclaredRename!.Subscription.ShouldEqual(FormerObserverSubscription.Unknown);
    [Fact] void should_warn_about_the_incomplete_confirmation() => _diagnosticLogger.ReceivedCalls().Count(_ =>
        _.GetMethodInfo().Name == nameof(ILogger.Log) &&
        Equals(_.GetArguments()[0], LogLevel.Warning) &&
        _.GetArguments()[1] is EventId id && id.Name == nameof(DiscoveryLogMessages.DeclaredRenameConfirmationTimedOut)).ShouldEqual(1);

    async Task<ObserverInformation> ConfirmUntilCancelled(CallInfo call)
    {
        _confirming.TrySetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, TimeProvider.System, call.Arg<CallContext>().CancellationToken);
        return new() { IsSubscribed = true };
    }
}
