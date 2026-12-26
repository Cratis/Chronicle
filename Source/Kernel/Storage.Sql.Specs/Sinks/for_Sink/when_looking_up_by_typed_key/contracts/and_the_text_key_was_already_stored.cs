// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.contracts;

public abstract class and_the_text_key_was_already_stored<THarness> : a_sink_with_a_typed_key<THarness>
    where THarness : ISqlSinkHarness, new()
{
    (int? Before, int? After, int Rows) _result;

    async Task Establish()
    {
        Arrange("""{"type":"string"}""");
        await Write("another-key", 1);
        await using var context = OpenInspectionContext();
        await context.Database.ExecuteSqlRawAsync("INSERT INTO typed_keys (id, count) VALUES ('0.1', 7)");
    }

    async Task Because()
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO");
        try
        {
            var before = await Count(0.1d);
            await Write(0.1d, 8, 2);
            _result = (before, await Count(0.1d), await Rows());
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact] void should_find_and_update_the_stored_row() => _result.ShouldEqual(((int?)7, (int?)8, 2));
}
