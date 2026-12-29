// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_FailedReplays;

/// <summary>
/// Silos stamp when a job was created by their own clocks, so the successful replay can be the earlier one. The unconfirmed one then came last.
/// </summary>
public class when_a_successful_replay_was_created_after_an_unconfirmed_one : given.failed_replays
{
    bool _mayBeLive;

    void Establish()
    {
        var unconfirmed = Replay(_now.AddHours(-8), _now.AddHours(-7), _observerKey);
        unconfirmed.StatusChanges[0].ExceptionMessages = ReplayCouldNotBeEnded.PromotionNotConfirmed(null).GetAllMessages();
        var successful = Replay(_now.AddHours(-6), _now.AddHours(-5), _observerKey, JobStatus.CompletedSuccessfully);
        _jobs =
        [
            unconfirmed,
            new JobStateWithLastHandledEvent
            {
                Id = successful.Id,
                Status = successful.Status,
                Created = successful.Created,
                StatusChanges = successful.StatusChanges,
                Request = successful.Request,
                ReadModelReplaced = true
            }
        ];
    }

    void Because() => _mayBeLive = FailedReplays.MayHaveLeftTheirReadModelLive(_jobs, _observerKey);

    [Fact] void should_still_say_that_the_read_model_may_be_live() => _mayBeLive.ShouldBeTrue();
}
