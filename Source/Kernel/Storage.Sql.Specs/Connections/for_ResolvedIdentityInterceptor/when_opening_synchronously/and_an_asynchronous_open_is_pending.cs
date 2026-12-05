// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Connections.for_ResolvedIdentityInterceptor.when_opening_synchronously;

public class and_an_asynchronous_open_is_pending : Specification
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<Task<InterceptionResult>> _asyncOpen = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<string?> _syncUser = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ICachingConnectionResolver _resolver;
    ResolvedIdentityInterceptor _interceptor;
    string? _username;

    void Establish()
    {
        var request = new ConnectionRequest(WellKnownConnectionStorage.PostgreSql, ConnectionPurpose.Runtime, new Dictionary<string, string>());
        _resolver = Substitute.For<ICachingConnectionResolver>();
        _resolver.Resolve(request).Returns(_ => Resolve());
        _interceptor = new(_resolver, request);
    }

    async Task Because()
    {
        var thread = new Thread(OpenOnNonPumpingThread) { IsBackground = true };
        thread.Start();
        Task<InterceptionResult> asyncOpen;
        try
        {
            asyncOpen = await _asyncOpen.Task.WaitAsync(_deadline);

            // Hold the first resolution until the synchronous open is blocked waiting for it.
            SpinWait.SpinUntil(() => thread.ThreadState.HasFlag(ThreadState.WaitSleepJoin), _deadline).ShouldBeTrue();
        }
        finally
        {
            _release.TrySetResult();
        }

        _username = await _syncUser.Task.WaitAsync(_deadline);
        await asyncOpen.WaitAsync(_deadline);
    }

    [Fact] void should_apply_the_resolved_identity_without_pumping_continuations() => _username.ShouldEqual("resolved-user");
    [Fact] void should_share_the_resolution_with_the_async_open() => _resolver.Received(1).Resolve(Arg.Any<ConnectionRequest>());

    async Task<ResolvedConnection> Resolve()
    {
        await _release.Task;
        return new(Identity: new(UserName: "resolved-user"));
    }

    void OpenOnNonPumpingThread()
    {
        SynchronizationContext.SetSynchronizationContext(new non_pumping_context());
        using var asyncConnection = new NpgsqlConnection("Host=postgres.example;Database=chronicle");
        using var syncConnection = new NpgsqlConnection("Host=postgres.example;Database=chronicle");
        try
        {
            var asyncOpen = _interceptor.ConnectionOpeningAsync(asyncConnection, null!, default).AsTask();
            _asyncOpen.SetResult(asyncOpen);
            _interceptor.ConnectionOpening(syncConnection, null!, default);
            asyncOpen.WaitAsync(_deadline).GetAwaiter().GetResult();
            _syncUser.SetResult(new NpgsqlConnectionStringBuilder(syncConnection.ConnectionString).Username);
        }
        catch (Exception exception)
        {
            _asyncOpen.TrySetException(exception);
            _syncUser.SetException(exception);
        }
    }

    sealed class non_pumping_context : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
        }
    }
}
