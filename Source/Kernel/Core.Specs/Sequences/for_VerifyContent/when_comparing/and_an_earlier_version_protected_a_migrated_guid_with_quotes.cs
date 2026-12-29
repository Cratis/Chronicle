// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sequences.for_VerifyContent.when_comparing;

public class and_an_earlier_version_protected_a_migrated_guid_with_quotes : given.a_migrated_formatted_protected_value
{
    async Task Establish()
    {
        await Store(
            """{"type":"object","properties":{"value":{"type":"string","format":"guid","compliance":[{"metadataType":"PII","details":""}]}}}""",
            """{"value":"abcdefab-1234-5678-9abc-def012345678"}""");
        StoreMigratedValueWithQuotes("abcdefab-1234-5678-9abc-def012345678");
    }

    async Task Because() => _result = await Verify();

    [Fact] void should_still_be_equal() => _result.Result.ShouldEqual(ContentVerificationResult.Equal);
}
