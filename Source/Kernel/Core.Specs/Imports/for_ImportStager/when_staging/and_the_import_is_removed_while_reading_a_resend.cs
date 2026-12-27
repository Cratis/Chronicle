// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

public class and_the_import_is_removed_while_reading_a_resend : given.a_stager
{
    async Task Establish()
    {
        await Stage(0, Event());
        _import.Get().Returns((ImportRecord?)null);
    }

    async Task Because() => _result = await Stage(0, Event());

    [Fact] void should_refuse_the_chunk() => _result.Error.ShouldContain("does not exist");
}
