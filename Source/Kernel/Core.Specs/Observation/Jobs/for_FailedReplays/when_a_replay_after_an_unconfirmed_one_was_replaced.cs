// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_FailedReplays;

/// <summary>
/// A replaced replay ends successfully without putting anything in place, and can do so before the one that replaced it is created.
/// </summary>
public class when_a_replay_after_an_unconfirmed_one_was_replaced : given.failed_replays
{
    bool _mayBeLive;

    void Establish()
    {
        var unconfirmed = Replay(_now.AddHours(-8), _now.AddHours(-7), _observerKey);
        unconfirmed.StatusChanges[0].ExceptionMessages = ReplayCouldNotBeEnded.PromotionNotConfirmed(null).GetAllMessages();
        _jobs = [unconfirmed, Replay(_now.AddHours(-6), _now.AddMinutes(-1), _observerKey, JobStatus.CompletedSuccessfully)];
    }

    void Because() => _mayBeLive = FailedReplays.MayHaveLeftTheirReadModelLive(_jobs, _observerKey, _now);

    [Fact] void should_still_say_that_the_read_model_may_be_live() => _mayBeLive.ShouldBeTrue();
}
