// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.contracts;

public abstract class and_the_key_column_is_text<THarness> : a_sink_with_a_typed_key<THarness>
    where THarness : ISqlSinkHarness, new()
{
    [Theory]
    [InlineData("double")]
    [InlineData("negative-int")]
    [InlineData("date-time")]
    [InlineData("guid")]
    public async Task should_update_find_and_remove_the_same_instance(string keyType)
    {
        object key = keyType switch
        {
            "double" => 0.1d,
            "negative-int" => -5,
            "date-time" => new DateTime(2024, 10, 27, 0, 30, 0),
            _ => TypedKeys.For(keyType).First
        };
        Arrange("""{"type":"string"}""");
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO");
        try
        {
            await Write(key, 1, 1);
            await Write(key, 2, 2);
            var updated = await Count(key);
            var rowsBeforeRemoval = await Rows();
            await Remove(key, 3);

            (updated, rowsBeforeRemoval, await Rows()).ShouldEqual(((int?)2, 1, 0));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
