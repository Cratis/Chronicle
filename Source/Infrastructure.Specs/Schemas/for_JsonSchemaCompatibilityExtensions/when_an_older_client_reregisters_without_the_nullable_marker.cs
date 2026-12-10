// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_JsonSchemaCompatibilityExtensions;

public class when_an_older_client_reregisters_without_the_nullable_marker : Specification
{
    JsonSchema _refined;

    void Because()
    {
        var stored = JsonSchema.FromJson("""{"type":"object","required":["value"],"properties":{"value":{"type":"string","format":"?"}}}""");
        var older = JsonSchema.FromJson("""{"type":"object","required":["value"],"properties":{"value":{"type":"string"}}}""");
        _refined = stored.MorePrecise(older);
    }

    [Fact] void should_keep_the_stored_marker() => _refined.ActualProperties["value"].Format.ShouldEqual("?");
    [Fact] void should_still_accept_a_missing_member() => _refined.Validate("{}").ShouldBeEmpty();
}
