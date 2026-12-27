// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

[PerFactSpecificationLifecycle]
public class and_a_chunk_is_sent_again_after_staging_closes : given.a_stager
{
    [Theory]
    [InlineData(ImportState.Validating)]
    [InlineData(ImportState.Committing)]
    [InlineData(ImportState.Completed)]
    public async Task should_report_a_counted_chunk_as_already_staged(ImportState state)
    {
        await Stage(0, Event());
        CloseImport(state, 1);

        _result = await Stage(0, Event());

        _result.AlreadyStaged.ShouldBeTrue();
    }

    [Theory]
    [InlineData(ImportState.Validating)]
    [InlineData(ImportState.Committing)]
    [InlineData(ImportState.Completed)]
    public async Task should_refuse_an_uncounted_chunk(ImportState state)
    {
        await Stage(1, Event());
        CloseImport(state, 1);

        _result = await Stage(1, Event());

        _result.Error.ShouldContain("accepts no more chunks");
    }
}
