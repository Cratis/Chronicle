// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Contracts.Sequences;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_ShapeClientWorker;

/// <summary>Proves a contract worker keeps its process identity and reapplies its two-namespace shape.</summary>
public class when_reapplying_after_session_loss : Specification
{
    readonly Guid _originalGeneration = Guid.NewGuid();
    readonly RecordingTransport _transport = new();
    ShapeClientWorker _worker = null!;
    bool _markerObserved;

    void Establish()
    {
        var profile = ShapeProfiles.Load(ShapeProfiles.Tenth) with { Namespaces = 2 };
        var catalog = ShapeCatalog.Generate(profile);
        _worker = new(
            _transport,
            ShapeContracts.Create(catalog, "reconnect", "MongoDB"),
            catalog.Namespaces,
            _originalGeneration,
            "original",
            "original-registrant",
            TimeProvider.System);
    }

    async Task Because()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _worker.StateChanged += state =>
        {
            if (!state.Ready) return;
            if (state.Applied == 1) first.TrySetResult();
            if (state.Applied == 2) second.TrySetResult();
        };
        var running = _worker.Run(deadline.Token);
        try
        {
            await first.Task.WaitAsync(deadline.Token);
            _transport.First.Lose();
            await second.Task.WaitAsync(deadline.Token);
            var marker = await _worker.AppendMarker("namespace-01", deadline.Token);
            _markerObserved = marker is not null && await _worker.ReadMarker(marker, deadline.Token);
        }
        finally
        {
            await deadline.CancelAsync();
            await running;
        }
    }

    [Fact]
    void should_replay_both_namespaces_with_the_same_identities_and_resume_work()
    {
        (_worker.State.Generation, _worker.State.ConnectionId, _worker.State.Lost).ShouldEqual((_originalGeneration, "original", 1));
        _transport.Connections.ShouldEqual(["original", "original"]);
        var first = _transport.First.Waves;
        var second = _transport.Second.Waves;
        second.Select(wave => (wave.Kind, wave.Requests.Length)).ShouldEqual(first.Select(wave => (wave.Kind, wave.Requests.Length)));
        var reapplied = second.SelectMany(wave => wave.Requests).ToArray();
        reapplied.OfType<RegisterRequest>().Select(request => (request.ConnectionId, request.Registrant))
            .ShouldEqual([("original", "original-registrant"), ("original", "original-registrant")]);
        reapplied.OfType<RegisterReactor>().Select(request => request.Namespace).Distinct().ShouldEqual(["namespace-00", "namespace-01"]);
        _transport.Second.Answered.ShouldBeTrue();
        _markerObserved.ShouldBeTrue();
    }

    sealed class RecordingTransport : IShapeTransport
    {
        internal RecordingSession First { get; } = new();
        internal RecordingSession Second { get; } = new();
        internal List<string> Connections { get; } = [];

        public IShapeSession Open(string connectionId, int attempt)
        {
            Connections.Add(connectionId);
            return attempt == 0 ? First : Second;
        }
    }

    sealed class RecordingSession : IShapeSession
    {
        readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AppendRequest? _marker;

        public Task Connected => Task.CompletedTask;
        public Task Closed => _closed.Task;
        internal List<ShapeWave> Waves { get; } = [];
        internal bool Answered { get; private set; }

        public async Task Apply(ShapeWave wave, ShapeSubscriber subscriber, CancellationToken cancellation)
        {
            Waves.Add(wave);
            if (wave.Kind == ShapeWaveKind.Observers)
            {
                var result = await subscriber.Answer(new EventsToObserve { Partition = "partition" }, cancellation);
                Answered = result.Partition == "partition" && result.State == ObservationState.Success;
            }
        }

        public Task<bool> Append(AppendRequest request, CancellationToken cancellation)
        {
            _marker = request;
            return Task.FromResult(true);
        }

        public Task<string?> Read(GetInstanceByKeyRequest request, CancellationToken cancellation) =>
            Task.FromResult(_marker is { } marker && marker.Namespace == request.Namespace && marker.EventSourceId == request.ReadModelKey
                ? marker.Content
                : null);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        internal void Lose() => _closed.TrySetResult();
    }
}
