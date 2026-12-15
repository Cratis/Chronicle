// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_discarding;

public class when_storage_cleanup_fails : given.a_rehearsal_to_discard
{
    readonly InvalidOperationException _failure = new();
    Exception? _error;
    BranchDescriptor? _afterFailure;
    int _eventsAfterFailure;

    void Establish() => _sink.RemoveForRehearsalDiscard("orders~staging").Returns(
        _ => Task.FromException(_failure),
        _ =>
        {
            _containers.Remove("orders~staging");
            return Task.CompletedTask;
        });

    async Task Because()
    {
        _error = await Catch.Exception(() => Discard());
        _afterFailure = await _catalog.Find(_scope);
        _eventsAfterFailure = _appended.OfType<RehearsalDiscarded>().Count();
        await Discard();
    }

    [Fact] void should_surface_the_failure() => _error.ShouldEqual(_failure);
    [Fact] void should_keep_the_original_entry_on_failure() => _afterFailure.ShouldEqual(_registered);
    [Fact] void should_not_record_a_discard_for_the_failed_attempt() => _eventsAfterFailure.ShouldEqual(0);
    [Fact] async Task should_allow_retry_to_finish_discarding() => (await _catalog.Find(_scope)).ShouldBeNull();
}
