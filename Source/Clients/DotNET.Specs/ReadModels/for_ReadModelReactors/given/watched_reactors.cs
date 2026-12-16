// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Subjects;
using System.Text.Json;
using System.Threading.Channels;
using Cratis.Chronicle.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReactors.given;

public class watched_reactors : Specification
{
    protected readonly Subject<ReadModelChangeset<Item>> _frames = new();
    protected readonly ConcurrentQueue<ReadModelChangeType> _changes = [];
    protected readonly ConcurrentQueue<EventContext> _contexts = [];
    readonly Channel<bool> _invocations = Channel.CreateUnbounded<bool>();
    protected ReadModelReactors _reactors;
    protected IClientArtifactsProvider _artifacts;
    protected EventContext _context;
    ServiceProvider _services;

    protected virtual ReadModelReactorOptions Options => new();

    protected virtual Task Handle(ReadModelChangeType changeType, EventContext context) => Task.CompletedTask;

    void Establish()
    {
        var eventStore = Substitute.For<IEventStore>();
        eventStore.Reducers.HasFor<Item>().Returns(true);
        eventStore.ReadModels.Watch<Item>().Returns(_frames);
        _artifacts = Substitute.For<IClientArtifactsProvider>();
        _artifacts.ReadModelReactors.Returns([typeof(Reactor)]);
        var activator = Substitute.For<IClientArtifactsActivator>();
        activator.Activate(Arg.Any<IServiceProvider>(), typeof(Reactor)).Returns(
            new ActivatedArtifact(new Reactor(), typeof(Reactor), Substitute.For<ILogger<ActivatedArtifact>>()));
        var invoker = Substitute.For<IReadModelReactorInvoker>();
        invoker.Invoke(eventStore, Arg.Any<object>(), Arg.Any<ReadModelReactorMethod>(), Arg.Any<object>(), Arg.Any<EventContext>(), Arg.Any<IServiceProvider>())
            .Returns(call =>
            {
                var changeType = call.ArgAt<ReadModelReactorMethod>(2).ChangeType;
                var context = call.ArgAt<EventContext>(4);
                _changes.Enqueue(changeType);
                _contexts.Enqueue(context);
                _invocations.Writer.TryWrite(true);
                return Handle(changeType, context);
            });
        _services = new ServiceCollection().BuildServiceProvider();
        _reactors = new(eventStore, _artifacts, activator, _services, invoker, new JsonSerializerOptions(), Substitute.For<ILogger<ReadModelReactors>>()) { Options = Options };
        _context = EventContext.EmptyWithEventSourceId("item");
        _reactors.Start();
    }

    protected void Emit(ReadModelChangeType type) => Emit(type, "item", _context);

    protected void Emit(ReadModelChangeType type, string modelKey, EventContext? context = null) => _frames.OnNext(new(
        EventStoreNamespaceName.Default,
        modelKey,
        type == ReadModelChangeType.Removed ? null : new Item(modelKey),
        type == ReadModelChangeType.Removed,
        type,
        context));

    protected async Task WaitForInvocations(int count)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        for (var i = 0; i < count; i++)
        {
            await _invocations.Reader.ReadAsync(deadline.Token);
        }
    }

    void Destroy()
    {
        _reactors.Dispose();
        _frames.Dispose();
        _services.Dispose();
    }

    public record Item(string Id);

    public class Reactor : IReadModelReactor
    {
        public void Added(Item item) { }
        public void Modified(Item item) { }
        public void Removed(Item item) { }
    }
}
