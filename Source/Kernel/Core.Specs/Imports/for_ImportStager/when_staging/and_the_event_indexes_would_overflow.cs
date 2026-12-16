// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.Imports.for_ImportStager.when_staging;

public class and_the_event_indexes_would_overflow : given.a_stager
{
    async Task Because() => _result = await _stager.Stage(
        _key,
        0,
        long.MaxValue,
        [Event(), Event()],
        [Identity.System, Identity.System]);

    [Fact] void should_refuse_the_chunk() => _result.Error.ShouldNotBeNull();
    [Fact] async Task should_stage_nothing() => (await _imports.GetChunkSummaries(_key.ImportId)).ShouldBeEmpty();
}
