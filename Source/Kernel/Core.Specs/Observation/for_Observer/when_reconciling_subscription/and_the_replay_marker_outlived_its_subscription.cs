// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_reconciling_subscription;

/// <summary>
/// A replay marker with no live subscription and a stopped replay job is not ownership of anything: the reconciliation
/// attaches the subscription and the replay resumes, so the observer is not left stranded.
/// </summary>
public class and_the_replay_marker_outlived_its_subscription : given.a_replaying_projection
{
    Task Because() => _observer.ReconcileSubscription<NullObserverSubscriber>(ObserverType.Projection, [EventType.Unknown], SiloAddress.Zero, false);

    [Fact] async Task should_attach_the_subscription() => (await _observer.IsSubscribed()).ShouldBeTrue();
    [Fact] async Task should_resume_the_replay() => await _jobsManager.Received().Resume(_replayJob);
    [Fact] async Task should_keep_the_replay_marker() => (await _observer.GetState()).IsReplaying.ShouldBeTrue();
}
