// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Storage.Imports;

namespace Cratis.Chronicle.Imports.for_ImportRetention;

public class when_an_expired_import_has_been_replaced_by_a_completed_one : given.an_import_retention
{
    ImportId _import;

    async Task Establish()
    {
        _import = await Import(ImportState.Failed, LongAgo);
        _grains[_import].DiscardIfEnded().Returns(async _ =>
        {
            await Replace();
            return await (await Activate(_import)).DiscardIfEnded();
        });

        // An activation of an earlier version removes every import that ended longer ago than the retention.
        _grains[_import].RemoveIfExpired().Returns(async _ =>
        {
            await Replace();
            await _imports.Remove(_import);
            return true;
        });
    }

    async Task Because() => await _retention.Sweep();

    [Fact] async Task should_keep_the_completed_import() => (await _imports.Get(_import))!.State.ShouldEqual(ImportState.Completed);

    Task Replace() => _imports.Save(new ImportRecord(_import, EventSequenceId.Log, OnInvalidEvent.Reject, LongAgo) { State = ImportState.Completed, LastActivity = LongAgo });
}
