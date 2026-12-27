// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Observation.for_ObserverStartPacer.given;
using Cratis.Chronicle.Schemas;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting;

public class and_confirming_a_subscription_uses_the_whole_deadline : given.a_detector
{
    static readonly TimeSpan _specTimeout = TimeSpan.FromSeconds(10);

    readonly StartClock _clock = new();
    readonly TaskCompletionSource _confirming = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish()
    {
        var schema = JsonSchema.FromType<EmailRequested>();
        var eventTypes = Substitute.For<Events.IEventTypes>();
        eventTypes.GetSchemaFor("email-requested").Returns(schema);
        _services.Services.EventTypes.AllEventTypes(Arg.Any<AllEventTypesRequest>(), Arg.Any<CallContext>())
            .Returns(QueryResult<IEnumerable<EventTypeDetailsResponse>>.Success(
                Guid.NewGuid(),
                [new() { Type = new() { Id = "send-email" }, Owner = EventTypeOwner.Client, Schema = schema.ToJson() }]));
        _services.Services.Observers.GetObserverInformation(Arg.Any<GetObserverInformationRequest>(), Arg.Any<CallContext>())
            .Returns(ConfirmUntilCancelled);
        _current = new(true, ImmutableList.Create(
            new DiscoveredArtifact(ArtifactKind.Reactor, "Renamed.SendEmail", null),
            new DiscoveredArtifact(ArtifactKind.EventType, "email-requested", null)));
        _detector = new(_services, "Testing", "default", eventTypes, _logger, _clock);
    }

    async Task Because()
    {
        var detecting = _detector.Detect(_current);
        await _confirming.Task.WaitAsync(_specTimeout, TimeProvider.System);
        _clock.Advance(TimeSpan.FromSeconds(5));
        _result = await detecting.WaitAsync(_specTimeout, TimeProvider.System);
    }

    [Fact] void should_keep_the_event_type_finding() => _result.ShouldContainOnly(new ArtifactIdentityDrift(ArtifactKind.EventType, "send-email", "email-requested"));

    async Task<ObserverInformation> ConfirmUntilCancelled(CallInfo call)
    {
        _confirming.TrySetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, TimeProvider.System, call.Arg<CallContext>().CancellationToken);
        return new() { IsSubscribed = false };
    }

    public record EmailRequested(string Recipient);
}
