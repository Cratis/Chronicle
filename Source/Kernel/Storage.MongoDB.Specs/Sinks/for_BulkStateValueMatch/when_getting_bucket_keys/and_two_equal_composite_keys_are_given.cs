// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Dynamic;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_BulkStateValueMatch.when_getting_bucket_keys;

public class and_two_equal_composite_keys_are_given
{
    [Fact] void should_share_a_bucket_key()
    {
        var first = new { region = "north", number = 1 }.AsExpandoObject();
        var second = new Dictionary<string, object?> { ["Number"] = 1, ["Region"] = "north" };

        BulkStateValueMatch.BucketKeys(first).Intersect(BulkStateValueMatch.BucketKeys(second)).Any().ShouldBeTrue();
    }
}
