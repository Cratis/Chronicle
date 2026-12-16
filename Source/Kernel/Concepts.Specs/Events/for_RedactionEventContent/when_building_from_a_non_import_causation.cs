// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.Concepts.Events.for_RedactionEventContent;

public class when_building_from_a_non_import_causation : Specification
{
    ExpandoObject _payload;

    void Because()
    {
        var causation = new Causation(
            DateTimeOffset.UtcNow,
            "command",
            new Dictionary<string, string> { ["importId"] = "x", ["eventIndex"] = "1" });
        _payload = RedactionEventContent.FromOriginal(
            "reason",
            "original",
            DateTimeOffset.UtcNow,
            CorrelationId.New(),
            [causation],
            [IdentityId.NotSet]).ToPayload();
    }

    [Fact] void should_not_carry_import_markers() => ((IDictionary<string, object?>)_payload).Keys.ShouldNotContain("importId");
}
