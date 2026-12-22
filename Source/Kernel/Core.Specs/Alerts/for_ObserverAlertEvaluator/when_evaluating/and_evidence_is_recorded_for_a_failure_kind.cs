// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Alerts.for_ObserverAlertEvaluator.when_evaluating;

/// <summary>
/// Evidence is persisted in alert events that older kernels read, and they cannot read a failure kind added after them.
/// The key store outage kind is therefore recorded as unknown, while the message keeps naming the key store.
/// </summary>
public class and_evidence_is_recorded_for_a_failure_kind : given.an_evaluator
{
    static readonly string _message = new ProtectedContentUnavailable("order-placed", 42UL).Message;

    [Theory]
    [InlineData(FailureKind.Unknown, FailureKind.Unknown)]
    [InlineData(FailureKind.Handling, FailureKind.Handling)]
    [InlineData(FailureKind.Timeout, FailureKind.Timeout)]
    [InlineData(FailureKind.Disconnected, FailureKind.Disconnected)]
    [InlineData(FailureKind.WaitingForHandler, FailureKind.WaitingForHandler)]
    [InlineData(FailureKind.ProtectedContentUnavailable, FailureKind.Unknown)]
    public void should_record_the_kind_and_message_when_raising(FailureKind kind, FailureKind recorded)
    {
        var partition = FailedPartition(FailedPartitionId.New(), TimeSpan.FromMinutes(10), failureKind: kind, message: _message);

        var evidence = Evaluate(SnapshotOf(partition)).Transitions.OfType<AlertRaised>().Single().Evidence;

        (evidence.FailureKind, evidence.Message).ShouldEqual((recorded, _message));
    }

    [Theory]
    [InlineData(FailureKind.Unknown, FailureKind.Unknown)]
    [InlineData(FailureKind.Handling, FailureKind.Handling)]
    [InlineData(FailureKind.Timeout, FailureKind.Timeout)]
    [InlineData(FailureKind.Disconnected, FailureKind.Disconnected)]
    [InlineData(FailureKind.WaitingForHandler, FailureKind.WaitingForHandler)]
    [InlineData(FailureKind.ProtectedContentUnavailable, FailureKind.Unknown)]
    public void should_record_the_kind_and_message_when_escalating(FailureKind kind, FailureKind recorded)
    {
        var id = FailedPartitionId.New();
        var partition = FailedPartition(id, TimeSpan.FromMinutes(10), isQuarantined: true, failureKind: kind, message: _message);

        var evidence = Evaluate(SnapshotOf(partition), OpenPartitionIncident(id)).Transitions.OfType<AlertEscalated>().Single().Evidence;

        (evidence.FailureKind, evidence.Message).ShouldEqual((recorded, _message));
    }
}
