// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.contracts;

public abstract class and_the_culture_is_not_english<THarness> : a_sink_with_a_typed_key<THarness>
    where THarness : ISqlSinkHarness, new()
{
    [Theory]
    [InlineData("double")]
    [InlineData("decimal")]
    [InlineData("date-time-utc")]
    public async Task should_find_the_instance_by_its_key(string keyType)
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO");
        try
        {
            var key = TypedKeys.For(keyType);
            Arrange(key.Schema);

            await Write(key.Second, 1, 1);
            await Write(key.Second, 2, 2);

            (await Count(key.Second)).ShouldEqual(2);
            (await Count(TypedKeys.TextOf(key.Second))).ShouldEqual(2);
            (await Rows()).ShouldEqual(1);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
