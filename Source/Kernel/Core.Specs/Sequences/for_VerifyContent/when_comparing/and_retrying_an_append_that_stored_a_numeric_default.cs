// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sequences.for_VerifyContent.when_comparing;

public class and_retrying_an_append_that_stored_a_numeric_default : given.a_mongodb_round_trip
{
    async Task Establish()
    {
        // An older append materialized the omitted property as zero in the stored document.
        const string schema = """{"type":"object","properties":{"value":{"type":"integer","format":"int32"}}}""";
        await StoreInMongoDB(schema, """{"value":0}""");
        _command = _command with { Content = "{}" };
    }

    async Task Because() => _result = await Verify();

    [Fact] void should_verify_the_identical_retry_as_equal() => _result.Result.ShouldEqual(ContentVerificationResult.Equal);
}
