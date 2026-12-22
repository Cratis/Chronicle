// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Chronicle.Federation.for_FederationEnrollmentStatus;

public class when_round_tripping_through_json : Specification
{
    FederationEnrollmentStatus _status;
    FederationEnrollmentStatus _result;

    void Establish() => _status = new(
        true,
        "kernel-1",
        "0a1b",
        new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
        "https://authority.example",
        "abcdef",
        false,
        true,
        new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero),
        "timeout",
        true);

    void Because() => _result = JsonSerializer.Deserialize<FederationEnrollmentStatus>(JsonSerializer.Serialize(_status))!;

    [Fact] void should_keep_every_value() => _result.ShouldEqual(_status);
}
