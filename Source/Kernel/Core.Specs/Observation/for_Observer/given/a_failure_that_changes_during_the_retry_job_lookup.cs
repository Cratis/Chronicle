// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class a_failure_that_changes_during_the_retry_job_lookup : when_manually_starting_partition_recovery.given.an_observer_with_a_failed_partition
{
    protected Guid? _oldToken;
    protected Guid? _tokenDuringLookup;
    protected string ReminderName => Observer.PartitionReminderName(_failure.Id);
    protected IEnumerable<Guid?> StartedTokens => _jobsManager.ReceivedCalls()
        .SelectMany(call => call.GetArguments())
        .OfType<RetryFailedPartitionRequest>()
        .Select(request => request.RecoveryToken);

    async Task Establish()
    {
        await _observer.PartitionFailed(Partition, 10UL, [], string.Empty, FailureKind.Handling);
        _oldToken = _failure.RetryStart!.Token;
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(async _ =>
        {
            if (_tokenDuringLookup is null)
            {
                await _observer.PartitionFailed(Partition, 20UL, [], string.Empty, FailureKind.Handling);
                _tokenDuringLookup = _failure.RetryStart!.Token;
            }
            return (IImmutableList<JobState>)ImmutableList<JobState>.Empty;
        });
    }
}
