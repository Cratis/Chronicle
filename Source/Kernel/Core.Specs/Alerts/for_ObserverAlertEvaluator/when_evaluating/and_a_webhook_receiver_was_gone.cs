// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Alerts;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Alerts.for_ObserverAlertEvaluator.when_evaluating;

public class and_a_webhook_receiver_was_gone : given.an_evaluator
{
    static readonly DateTimeOffset _occurred = _now.AddHours(-1);
    AlertRaised _raised;
    ObserverAlertEvaluation _repeated;
    ObserverAlertEvaluation _reactivated;

    void Because()
    {
        var retired = SnapshotOf() with
        {
            Disposition = AlertDisposition.Retired,
            LifecycleId = Guid.NewGuid(),
            WebhookRetirement = new("https://receiver.example:8443", _occurred)
        };
        var first = Evaluate(retired);
        _raised = first.Transitions.OfType<AlertRaised>().Single();
        var open = first.ApplyTo([]);
        _repeated = _evaluator.Evaluate(retired, open, _now);
        _reactivated = _evaluator.Evaluate(SnapshotOf(), open, _now);
    }

    [Fact] void should_raise_a_single_gone_incident_with_the_receiver_and_original_timestamp()
    {
        _raised.Condition.ShouldEqual(AlertConditionKind.WebhookReceiverGone);
        _raised.Evidence.Message.ShouldContain("https://receiver.example:8443");
        _raised.Evidence.FirstFailure.ShouldEqual(_occurred);
        _repeated.Transitions.ShouldBeEmpty();
    }

    [Fact] void should_clear_the_incident_after_reactivation() => _reactivated.Transitions.OfType<AlertCleared>().Single().IncidentId.ShouldEqual(_raised.IncidentId);
}
