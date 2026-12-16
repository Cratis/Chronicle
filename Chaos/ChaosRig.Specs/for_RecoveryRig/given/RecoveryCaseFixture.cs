// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Chaos.for_RecoveryRig.given;

/// <summary>A controllable two-kernel case with independent clients and recorded operations.</summary>
internal sealed class RecoveryCaseFixture : IRecoveryTopology
{
    static readonly DateTimeOffset _started = DateTimeOffset.UnixEpoch;
    readonly RecoveryClient[] _clients;
    int _firstStarts;
    int _secondStarts;

    internal RecoveryCaseFixture() => _clients = [new(Operations), new(Operations)];

    public (string ClusterId, IPEndPoint First, IPEndPoint Second) ExpectedPair { get; } =
        ("pair", IPEndPoint.Parse("172.20.0.2:11111"), IPEndPoint.Parse("172.20.0.3:11111"));

    internal List<string> Operations { get; } = [];
    internal RecoveryKernel? MissingLimit { get; init; }
    internal bool OomDuringLoad { get; init; }
    internal bool FirstStopsAfterMarker { get; init; }
    internal int ExtraStarts { get; init; }
    internal bool MissingMarker { get; init; }
    internal bool MissingFirstFence { get; init; }
    internal int FirstMarkerReads => _clients[0].MarkerReads;
    internal bool HungInspection { get; init; }
    internal bool SiloDeclaredDead { get; init; }
    internal bool ReplaceProcess { get; init; }
    bool Loaded { get; set; }

    public async Task<RecoverySnapshot> Inspect(CancellationToken cancellation)
    {
        // Deliberately ignores the case token: the rig must bound even an uncooperative observation.
        if (HungInspection) await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None);
        var first = _firstStarts + (Loaded && OomDuringLoad ? 1 : 0);
        return new(
            Evidence(RecoveryKernel.First, first, Loaded && OomDuringLoad ? 1 : 0),
            Evidence(RecoveryKernel.Second, _secondStarts, 0),
            [new(ExpectedPair.ClusterId, ExpectedPair.First), new(ExpectedPair.ClusterId, ExpectedPair.Second)],
            SiloDeclaredDead);
    }

    public Task PauseBoth(CancellationToken cancellation)
    {
        Operations.Add("pause");
        foreach (var client in _clients) client.State = client.State with { Lost = 1, Ready = false };
        return Task.CompletedTask;
    }

    public Task ResumeBoth(CancellationToken cancellation)
    {
        Operations.Add("resume");
        foreach (var client in _clients) client.State = client.State with { Applied = 2, Ready = true };
        if (ReplaceProcess) _clients[0].State = _clients[0].State with { Generation = Guid.NewGuid() };
        return Task.CompletedTask;
    }

    public Task Restart(RecoveryKernel kernel, CancellationToken cancellation)
    {
        if (kernel == RecoveryKernel.First)
        {
            Operations.Add("restart-a");
            _firstStarts = 1 + ExtraStarts;
            _clients[0].MissingMarker = MissingFirstFence;
        }
        else
        {
            Operations.Add("restart-b");
            _secondStarts = 1;
        }
        return Task.CompletedTask;
    }

    internal RecoveryRig Create(TimeSpan? deadline = null) => new(this, Start, new ImmediatePollClock(), deadline ?? TimeSpan.FromMinutes(15));

    Task<IReadOnlyList<IRecoveryClient>> Start(CancellationToken cancellation)
    {
        Operations.Add("load");
        Loaded = true;
        _clients[^1].MissingMarker = MissingMarker;
        return Task.FromResult<IReadOnlyList<IRecoveryClient>>(_clients);
    }

    KernelRecoveryEvidence Evidence(RecoveryKernel kernel, int starts, int oomKills)
    {
        var running = kernel != RecoveryKernel.First || !FirstStopsAfterMarker || FirstMarkerReads == 0;
        return new(new(0, _started.AddSeconds(starts), running ? 0 : 1, false) { Running = running }, kernel != MissingLimit, starts, oomKills);
    }

    sealed class RecoveryClient(List<string> operations) : IRecoveryClient
    {
        public IReadOnlyList<string> Namespaces => ["namespace-00"];
        public ShapeClientState State { get; set; } = new(Guid.NewGuid(), Guid.NewGuid().ToString("D"), 1, 0, true);
        internal bool MissingMarker { get; set; }
        internal int MarkerReads { get; private set; }

        public Task<ShapeMarker?> AppendMarker(string @namespace, CancellationToken cancellation) =>
            Task.FromResult<ShapeMarker?>(new(@namespace, Guid.NewGuid().ToString("D")));

        public Task<bool> ReadMarker(ShapeMarker marker, CancellationToken cancellation)
        {
            MarkerReads++;
            if (!MissingMarker) operations.Add(marker.Value);
            return Task.FromResult(!MissingMarker);
        }
    }

    sealed class ImmediatePollClock : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(callback, state, dueTime == TimeSpan.FromSeconds(1) ? TimeSpan.Zero : dueTime, period);
    }
}
