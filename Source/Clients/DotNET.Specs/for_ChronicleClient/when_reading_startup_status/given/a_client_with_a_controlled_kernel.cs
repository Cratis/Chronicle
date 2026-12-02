// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;

namespace Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status.given;

public class a_client_with_a_controlled_kernel : for_EventStore.when_preparing_for_registration.given.an_explicit_store
{
    protected static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);
    protected readonly ControlledClock _clock = new();
    protected readonly IEventStoreNamespaceResolver _resolver = Substitute.For<IEventStoreNamespaceResolver>();
    protected ChronicleClient _client;

    void Establish()
    {
        _options.RegistrationRetry.MaxAttempts = 1;
        _client = new(_clock, _connection, _options, _artifacts, _provider, namespaceResolver: _resolver);
        _services.Projections.GetRegistrationStatus(Arg.Any<GetRegistrationStatusRequest>()).Returns(new RegistrationStatus { State = RegistrationState.Applied });
    }

    protected EventStoreStartupStatus Read(RegistrationMode mode = RegistrationMode.Inline, EventStoreNamespaceName? @namespace = null) =>
        ((IChronicleClient)_client).GetStartupStatus("the-store", @namespace ?? EventStoreNamespaceName.Default, mode);

    protected Task<IEventStore> Open(RegistrationMode mode = RegistrationMode.Inline) =>
        _client.GetEventStore("the-store", EventStoreNamespaceName.Default, mode);

    protected async Task<IEventStore> OpenConnected(RegistrationMode mode = RegistrationMode.Inline)
    {
        await _connection.Lifecycle.Connected().WaitAsync(_deadline, TimeProvider.System);
        return await Open(mode).WaitAsync(_deadline, TimeProvider.System);
    }

    void Destroy() => _client.Dispose();

    protected sealed class ControlledClock : TimeProvider
    {
        readonly DateTimeOffset _start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Interlocked.Read(ref _ticks);
        public override DateTimeOffset GetUtcNow() => _start.AddTicks(GetTimestamp());
        public void Advance(TimeSpan time) => Interlocked.Add(ref _ticks, time.Ticks);
    }
}
