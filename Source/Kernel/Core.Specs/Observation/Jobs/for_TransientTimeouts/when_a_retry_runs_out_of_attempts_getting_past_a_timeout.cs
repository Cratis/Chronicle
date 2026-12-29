// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Observation.Jobs.for_TransientTimeouts;

public class when_a_retry_runs_out_of_attempts_getting_past_a_timeout : given.a_step_that_ended_with_a_timeout
{
    readonly Guid _token = Guid.NewGuid();
    readonly IObserver _observer = Substitute.For<IObserver>();

    Task Because() => TransientTimeouts.ReportPartitionFailedWhenAttemptsAreExhausted(_observer, _timedOut, _options, NullLogger.Instance, recoveryToken: _token);

    [Fact] void should_include_the_start_token_in_the_failure_report() => _observer.Received(1).PartitionFailedWithDeliveryFence(
        _partition,
        Arg.Any<EventSequenceNumber>(),
        Arg.Any<IEnumerable<string>>(),
        string.Empty,
        FailureKind.Timeout,
        Arg.Is<PartitionFailureContext>(context => context.RecoveryToken == _token));
}
