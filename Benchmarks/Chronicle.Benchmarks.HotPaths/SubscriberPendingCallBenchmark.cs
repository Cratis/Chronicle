// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using BenchmarkDotNet.Attributes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics.Load;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orleans.Serialization.Invocation;

namespace Cratis.Chronicle.Benchmarks.HotPaths;

/// <summary>Measures the pending-call filter inside a subscriber dispatch with and without observer attribution.</summary>
[MemoryDiagnoser]
[InProcess]
public class SubscriberPendingCallBenchmark
{
    readonly Key _partition = "partition";
    readonly ObserverSubscriberContext _context = new(null);
    readonly Dispatch _subscriber = new();
    readonly IReadOnlyList<AppendedEvent> _events = [AppendedEvent.EmptyWithEventSequenceNumber(EventSequenceNumber.First)];

    /// <summary>Gets or sets whether the subscriber dispatch carries an identity scope.</summary>
    [Params(false, true)]
    public bool HasIdentity { get; set; }

    /// <summary>Dispatches a subscriber call through the outgoing filter.</summary>
    /// <returns>The subscriber's answer.</returns>
    [Benchmark]
    public Task<ObserverSubscriberResult> DispatchThroughFilter()
    {
        var measurement = HasIdentity
            ? default(SubscriberCallMeasurement) with { Subject = new("observer", ObserverType.Reactor, "store", "namespace") }
            : default;
        return _subscriber.OnNextWithin(TimeSpan.Zero, _partition, _events, _context, measurement, CancellationToken.None);
    }

    sealed class Dispatch() : GrainReference(_reference, IdSpan.Create("observer#store#namespace#event-log#partition#silo")), IObserverSubscriber
    {
        static readonly GrainReferenceShared _reference = new(GrainType.Create("subscriber"), default, 0, null!, default, null!, null!, null!);
        readonly GrainCallLoadOutgoingFilter _filter = new(new KernelLoad(Options.Create(new ChronicleOptions()), NullLogger<KernelLoad>.Instance, null, TimeProvider.System));
        readonly Task<ObserverSubscriberResult> _answer = Task.FromResult(ObserverSubscriberResult.Ok(EventSequenceNumber.First));
        CallContext? _call;

        public async Task<ObserverSubscriberResult> OnNext(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context)
        {
            await _filter.Invoke(_call ??= new(GrainId));
            return await _answer;
        }
    }

    sealed class CallContext(GrainId target) : IOutgoingGrainCallContext
    {
        static readonly MethodInfo _method = typeof(IObserverSubscriber).GetMethod(nameof(IObserverSubscriber.OnNext))!;

        public IInvokable Request => throw new NotSupportedException();
        public object Grain => throw new NotSupportedException();
        public GrainId? SourceId => null;
        public GrainId TargetId { get; } = target;
        public GrainInterfaceType InterfaceType => default;
        public string InterfaceName => nameof(IObserverSubscriber);
        public string MethodName => nameof(IObserverSubscriber.OnNext);
        public MethodInfo InterfaceMethod => _method;
        public IGrainContext? SourceContext => null;
        public object? Result { get; set; }
        public Response? Response { get; set; }

        public Task Invoke() => Task.CompletedTask;
    }
}
