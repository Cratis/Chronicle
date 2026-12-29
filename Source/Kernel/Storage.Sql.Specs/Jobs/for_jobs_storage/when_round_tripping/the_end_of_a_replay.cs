// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.Sql.Jobs.for_jobs_storage.when_round_tripping;

public class the_end_of_a_replay : given.a_jobs_database
{
    JobStateWithLastHandledEvent _withEnd;
    JobStateWithLastHandledEvent _legacy;

    async Task Because()
    {
        var request = new ReplayObserverRequest(new("observer", "event-store", "namespace", EventSequenceId.Log), ObserverType.Reactor, []);
        _jobTypes.GetRequestClrTypeFor(Arg.Any<JobType>())
            .Returns(Result.Success<Type, IJobTypes.GetRequestClrTypeForError>(typeof(ReplayObserverRequest)));

        _withEnd = await RoundTripJob(new JobStateWithLastHandledEvent { Request = request, ReplayEndSequenceNumber = 42UL });
        _legacy = await RoundTripJob(new JobStateWithLastHandledEvent { Request = request, ReplayEndSequenceNumber = 42UL }, nameof(JobStateWithLastHandledEvent.ReplayEndSequenceNumber));
    }

    [Fact] void should_keep_the_end() => _withEnd.ReplayEndSequenceNumber.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_read_an_older_state_as_having_no_end() => _legacy.ReplayEndSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
