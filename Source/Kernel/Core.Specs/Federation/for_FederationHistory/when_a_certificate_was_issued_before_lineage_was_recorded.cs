// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Federation.for_FederationHistory;

public class when_a_certificate_was_issued_before_lineage_was_recorded : Specification
{
    /// <summary>
    /// The payload as it was stored before RequestKey and PredecessorSerial existed.
    /// </summary>
    const string HistoricalPayload = """
        {
          "EnrollmentId": "enrollment",
          "Subject": "acme",
          "Instance": "prod",
          "Identity": "spiffe://example/customer/acme/kernel/prod",
          "NotBefore": "2026-01-01T00:00:00+00:00",
          "NotAfter": "2026-01-15T00:00:00+00:00",
          "Reason": "renewal",
          "ActedBy": "spiffe://example/customer/acme/kernel/prod"
        }
        """;

    FederationCertificateHistory _history;
    FederationIssuedCertificateState _state;
    EventType _eventType;

    void Establish() => _history = new();

    void Because()
    {
        var historical = JsonSerializer.Deserialize<FederationCertificateIssued>(HistoricalPayload)!;
        _history.Apply("serial-1", historical);
        _state = _history.FindCertificate("serial-1")!;
        _eventType = typeof(FederationCertificateIssued).GetEventType();
    }

    [Fact] void should_replay_without_a_predecessor() => _state.PredecessorSerial.ShouldBeNull();
    [Fact] void should_replay_without_a_request_key() => _state.RequestKey.ShouldBeNull();
    [Fact] void should_replay_without_the_certificate_bytes() => _state.Certificate.ShouldBeNull();
    [Fact] void should_keep_the_recorded_certificate() => _state.Identity.ShouldEqual("spiffe://example/customer/acme/kernel/prod");
    [Fact] void should_stay_on_the_existing_generation() => _eventType.Generation.Value.ShouldEqual(1u);
}
