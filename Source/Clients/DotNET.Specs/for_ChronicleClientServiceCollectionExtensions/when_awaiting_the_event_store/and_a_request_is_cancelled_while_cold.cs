// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.for_ChronicleClientServiceCollectionExtensions.when_awaiting_the_event_store;

public class and_a_request_is_cancelled_while_cold : given.a_host_awaiting_a_cold_event_store
{
    Exception? _failure;
    IEventStore _otherStore;
    IEventStore _laterStore;

    async Task Because()
    {
        using var firstScope = CreateScope("tenant-a", out var firstAccessor);
        using var secondScope = CreateScope("tenant-a", out var secondAccessor);
        using var cancellation = new CancellationTokenSource();

        var firstOpen = await StartOpen(firstAccessor, cancellation.Token);
        var secondOpen = await StartOpen(secondAccessor);

        await cancellation.CancelAsync().WaitAsync(Deadline);
        _failure = await Record.ExceptionAsync(() => firstOpen.WaitAsync(Deadline));
        _connected.SetResult();
        _otherStore = await secondOpen.WaitAsync(Deadline);

        using var laterScope = CreateScope("tenant-a", out var laterAccessor);
        _laterStore = await laterAccessor.GetEventStore().WaitAsync(Deadline);
    }

    [Fact] void should_cancel_the_cancelled_request() => Assert.IsType<OperationCanceledException>(_failure, exactMatch: false);
    [Fact] void should_complete_the_other_request() => _otherStore.Namespace.Value.ShouldEqual("tenant-a");
    [Fact] void should_resolve_the_same_store_in_a_later_scope() => Assert.Same(_otherStore, _laterStore);
}
