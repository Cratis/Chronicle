// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Imports.for_Import.when_removing_if_expired;

public class and_it_failed_before_its_commit_started : given.an_import
{
    bool _removed;

    async Task Establish()
    {
        await Begin();
        await StageChunk(0, 1);
        await _grain.Complete(1, 1);
        await _grain.Fail("invalid");
        _time.Now += TimeSpan.FromHours(25);
    }

    async Task Because() => _removed = await _grain.RemoveIfExpired();

    [Fact] void should_remove_it() => _removed.ShouldBeTrue();
}
