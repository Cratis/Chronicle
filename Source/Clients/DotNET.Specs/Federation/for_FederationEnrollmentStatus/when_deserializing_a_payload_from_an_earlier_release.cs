// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Chronicle.Federation.for_FederationEnrollmentStatus;

public class when_deserializing_a_payload_from_an_earlier_release : Specification
{
    const string Payload = """
        {
            "Enrolled": true,
            "Identity": "kernel-1",
            "Serial": "0a1b",
            "NotAfter": "2027-01-01T00:00:00+00:00",
            "RenewAfter": "2026-12-01T00:00:00+00:00",
            "Endpoint": "https://authority.example",
            "AuthorityFingerprint": "abcdef",
            "Expired": false
        }
        """;

    FederationEnrollmentStatus _result;

    void Because() => _result = JsonSerializer.Deserialize<FederationEnrollmentStatus>(Payload)!;

    [Fact] void should_read_the_enrollment() => _result.ShouldEqual(new FederationEnrollmentStatus(
        true,
        "kernel-1",
        "0a1b",
        new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
        "https://authority.example",
        "abcdef",
        false));
}
