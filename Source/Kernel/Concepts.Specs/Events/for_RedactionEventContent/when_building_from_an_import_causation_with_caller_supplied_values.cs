// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.Concepts.Events.for_RedactionEventContent;

public class when_building_from_an_import_causation_with_caller_supplied_values : Specification
{
    ExpandoObject _payload;

    void Because()
    {
        var causation = new Causation(
            DateTimeOffset.UtcNow,
            CausationType.Import,
            new Dictionary<string, string> { ["importId"] = "free text that is not an identifier", ["eventIndex"] = "also free text" });
        _payload = RedactionEventContent.FromOriginal(
            "reason",
            "original",
            DateTimeOffset.UtcNow,
            CorrelationId.New(),
            [causation],
            [IdentityId.NotSet]).ToPayload();
    }

    [Fact] void should_not_keep_the_values() => ((IDictionary<string, object?>)_payload).Keys.ShouldNotContain("importId");
}
