// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Configuration;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Servers;

/// <summary>
/// Represents the cluster-wide view of running server instances and their live resource usage.
/// </summary>
/// <remarks>
/// This is a live snapshot only - no history is persisted. Nothing is polled while nobody observes; every
/// observer on this silo shares the same poll, so watching costs the same no matter how many are watching.
/// </remarks>
[Singleton]
public sealed class ServerInstancesQuery
{
    readonly IGrainFactory _grainFactory;
    readonly ILogger<ServerInstancesQuery> _logger;
    readonly IScheduler _scheduler;
    readonly IObservable<IEnumerable<ServerInstanceDetails>> _snapshots;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerInstancesQuery"/> class.
    /// </summary>
    /// <param name="grainFactory"><see cref="IGrainFactory"/> to get grains with.</param>
    /// <param name="options"><see cref="IOptions{ChronicleOptions}"/> for configuration.</param>
    /// <param name="logger"><see cref="ILogger{ServerInstancesQuery}"/> for logging.</param>
    public ServerInstancesQuery(IGrainFactory grainFactory, IOptions<ChronicleOptions> options, ILogger<ServerInstancesQuery> logger)
        : this(
            grainFactory,
            options,
            logger,
            TaskPoolScheduler.Default.DisableOptimizations(typeof(ISchedulerLongRunning))) // Otherwise every observer holds a thread of its own.
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerInstancesQuery"/> class with a specific scheduler.
    /// </summary>
    /// <param name="grainFactory"><see cref="IGrainFactory"/> to get grains with.</param>
    /// <param name="options"><see cref="IOptions{ChronicleOptions}"/> for configuration.</param>
    /// <param name="logger"><see cref="ILogger{ServerInstancesQuery}"/> for logging.</param>
    /// <param name="scheduler">The <see cref="IScheduler"/> that paces the polls and delivers the snapshots.</param>
    internal ServerInstancesQuery(IGrainFactory grainFactory, IOptions<ChronicleOptions> options, ILogger<ServerInstancesQuery> logger, IScheduler scheduler)
    {
        _grainFactory = grainFactory;
        _logger = logger;
        _scheduler = scheduler;
        _snapshots = ShareSnapshots(TimeSpan.FromSeconds(options.Value.Servers.ObserveIntervalSeconds));
    }

    /// <summary>
    /// Gets every running server instance (silo) in the cluster, with a live snapshot of its CPU and memory usage.
    /// </summary>
    /// <returns>A collection of <see cref="ServerInstanceDetails"/>.</returns>
    /// <remarks>
    /// The per-silo lookups are issued together, so a faulting silo no longer aborts the sweep before the
    /// remaining silos are asked - every silo is queried, and the first fault surfaces once they have all
    /// settled rather than immediately. A fault still fails the whole call rather than returning a partial
    /// cluster view.
    /// </remarks>
    public async Task<IEnumerable<ServerInstanceDetails>> GetAll()
    {
        var management = _grainFactory.GetGrain<IManagementGrain>(0);
        var hosts = await management.GetHosts(onlyActive: true);
        return await Task.WhenAll(hosts.Select(host => GetInstance(host.Key, host.Value)));
    }

    /// <summary>
    /// Observes every running server instance in the cluster, polling for fresh CPU and memory snapshots at
    /// the configured interval.
    /// </summary>
    /// <param name="cancellationToken"><see cref="CancellationToken"/> for cancelling the observation.</param>
    /// <returns>An observable of collections of <see cref="ServerInstanceDetails"/>.</returns>
    /// <remarks>
    /// A silo that does not answer is left out of the snapshot until it answers again. A poll that gets no
    /// answer at all is skipped, so observers keep the last known snapshot rather than seeing an empty cluster.
    /// </remarks>
    public IObservable<IEnumerable<ServerInstanceDetails>> ObserveAll(CancellationToken cancellationToken) =>
        _snapshots.ObserveOn(_scheduler).TakeUntil(cancellationToken);

    IObservable<IEnumerable<ServerInstanceDetails>> ShareSnapshots(TimeSpan interval)
    {
        var pause = Observable.Timer(interval, _scheduler).Select(_ => (IEnumerable<ServerInstanceDetails>?)null);

        // The pause starts when a poll has settled, which is what keeps polls from overlapping.
        var polls = Observable
            .FromAsync(Poll)
            .Concat(pause)
            .Repeat()
            .Where(snapshot => snapshot is not null)
            .Select(snapshot => snapshot!)
            .DistinctUntilChanged(ServerInstancesComparer.Instance);

        // Starts on the scheduler rather than on the first observer's call. SubscribeOn would do that too, but it also
        // schedules the disposal, so another poll could start after the last observer has left.
        return ShareWhileObserved(Observable.Timer(TimeSpan.Zero, _scheduler).SelectMany(_ => polls));
    }

    /// <summary>
    /// Shares one subscription to the source, and its latest value, for as long as anyone observes.
    /// </summary>
    /// <param name="source">The observable to share.</param>
    /// <returns>The shared observable.</returns>
    /// <remarks>
    /// The subscription and the latest value are replaced together when the first observer arrives. RefCount over
    /// a reused subject does not do that: an observer arriving while the last one leaves can join the subscription
    /// that is being disposed, and then gets an outdated snapshot and no further ones.
    /// </remarks>
    static IObservable<IEnumerable<ServerInstanceDetails>> ShareWhileObserved(IObservable<IEnumerable<ServerInstanceDetails>> source)
    {
        var gate = new Lock();
        var observers = 0;
        var shared = Observable.Empty<IEnumerable<ServerInstanceDetails>>();
        var connection = Disposable.Empty;

        return Observable.Create<IEnumerable<ServerInstanceDetails>>(observer =>
        {
            IObservable<IEnumerable<ServerInstanceDetails>> joined;
            lock (gate)
            {
                if (observers++ == 0)
                {
                    var started = source.Replay(1);
                    connection = ConnectDetached(started);
                    shared = started;
                }

                joined = shared;
            }

            var subscription = joined.Subscribe(observer);
            return Disposable.Create(() =>
            {
                subscription.Dispose();
                var abandoned = Disposable.Empty;
                lock (gate)
                {
                    if (--observers == 0)
                    {
                        abandoned = connection;
                    }
                }

                abandoned.Dispose();
            });
        });
    }

    /// <summary>
    /// Connects without the caller's execution context, so the shared polls do not run with the request context of
    /// whoever happened to observe first.
    /// </summary>
    /// <param name="source">The observable to connect.</param>
    /// <returns>The connection.</returns>
    static IDisposable ConnectDetached(IConnectableObservable<IEnumerable<ServerInstanceDetails>> source)
    {
        if (ExecutionContext.IsFlowSuppressed())
        {
            return source.Connect();
        }

        using (ExecutionContext.SuppressFlow())
        {
            return source.Connect();
        }
    }

    async Task<IEnumerable<ServerInstanceDetails>?> Poll()
    {
        try
        {
            var management = _grainFactory.GetGrain<IManagementGrain>(0);
            var hosts = await management.GetHosts(onlyActive: true);
            var answers = await Task.WhenAll(hosts.Select(host => TryGetInstance(host.Key, host.Value)));
            var instances = answers.OfType<ServerInstanceDetails>().ToArray();
            return instances.Length > 0 ? instances : null;
        }
        catch (Exception exception)
        {
            _logger.FailedToPollServerInstances(exception);
            return null;
        }
    }

    async Task<ServerInstanceDetails?> TryGetInstance(SiloAddress silo, SiloStatus status)
    {
        try
        {
            return await GetInstance(silo, status);
        }
        catch (Exception exception)
        {
            _logger.FailedToGetServerInstanceMetrics(silo, exception);
            return null;
        }
    }

    async Task<ServerInstanceDetails> GetInstance(SiloAddress silo, SiloStatus status)
    {
        var metrics = await _grainFactory.GetServerInstance(silo).GetMetrics();
        var address = silo.ToParsableString();
        return new(address, address, status.ToString(), metrics.CpuUsagePercentage, metrics.WorkingSetBytes);
    }

    sealed class ServerInstancesComparer : IEqualityComparer<IEnumerable<ServerInstanceDetails>?>
    {
        public static readonly ServerInstancesComparer Instance = new();

        public bool Equals(IEnumerable<ServerInstanceDetails>? x, IEnumerable<ServerInstanceDetails>? y)
        {
            if (x is null || y is null)
            {
                return ReferenceEquals(x, y);
            }

            return x.Select(Identity).Order().SequenceEqual(y.Select(Identity).Order());
        }

        public int GetHashCode(IEnumerable<ServerInstanceDetails>? obj) => 0;

        /// <summary>
        /// Gets the identity of a server instance, covering every value observers display - including the
        /// live CPU/memory numbers, so a watching Workbench sees them tick on every poll. The comparer's
        /// suppression then only kicks in when a poll produces an identical snapshot, which in practice
        /// means an idle cluster.
        /// </summary>
        /// <param name="instance">The <see cref="ServerInstanceDetails"/> to get the identity of.</param>
        /// <returns>The identity as a string.</returns>
        static string Identity(ServerInstanceDetails instance) =>
            $"{instance.Address}/{instance.Status}/{instance.CpuUsagePercentage:F2}/{instance.MemoryUsageBytes}";
    }
}
