// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Reactors;
using ProtoBuf.Grpc;
using FormerlyKnownAs = Cratis.Chronicle.Observation.FormerlyKnownAsAttribute;

namespace Cratis.Chronicle.Discovery.for_ArtifactIdentityDriftDetector.when_detecting.given;

public class a_detector_with_a_declared_former_id : a_detector
{
    protected const string FormerId = "Original.SendEmail";
    protected const string CurrentId = "New.SendNotification";
    protected const string FormerSequence = "inbox-old";
    protected ObserverInformation _former;

    void Establish()
    {
        _former = new()
        {
            Id = FormerId,
            EventSequenceId = FormerSequence,
            Type = ObserverType.Reactor,
            Owner = ObserverOwner.Client,
            NextEventSequenceNumber = 12,
            TailEventSequenceNumber = 21,
            HandledEventCount = 8,
            LastHandledEventSequenceNumber = 11,
            RunningState = Contracts.Observation.ObserverRunningState.Active,
            IsSubscribed = true
        };
        _services.Services.Observers.GetObservers(Arg.Any<AllObserversRequest>(), Arg.Any<CallContext>()).Returns([_former]);
        Declare(typeof(SendNotification));
    }

    protected void Declare(Type type) => _current = new(true, ImmutableList.Create(new DiscoveredArtifact(ArtifactKind.Reactor, CurrentId, type)));

    [FormerlyKnownAs(FormerId)]
    public class SendNotification;

    [FormerlyKnownAs(FormerId)]
    [StartAtTail]
    public class SendOnlyNewNotifications;
}
