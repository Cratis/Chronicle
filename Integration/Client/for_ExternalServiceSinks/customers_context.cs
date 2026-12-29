// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reducers;

namespace Cratis.Chronicle.Integration.for_ExternalServiceSinks;

/// <summary>
/// What stores the state in the external service.
/// </summary>
public enum ReadModelKind
{
    /// <summary>
    /// A model-bound projection.
    /// </summary>
    Projection = 0,

    /// <summary>
    /// A reducer.
    /// </summary>
    Reducer = 1
}

/// <summary>
/// The base of the contexts that run a real kernel against an in-process external service.
/// </summary>
/// <param name="fixture">The fixture.</param>
/// <param name="grpc">Whether the service is a gRPC service, and an HTTP service otherwise.</param>
/// <param name="kind">What stores the state in the service.</param>
public abstract class customers_context(ChronicleFixture fixture, bool grpc, ReadModelKind kind) : Specification(fixture)
{
    public readonly EventSourceId Source = EventSourceId.New();

    IProjectionHandler? _projection;
    IReducerHandler? _reducer;

    Guid _captureId;

    public InProcessExternalService Service { get; private set; } = default!;

    public override IEnumerable<Type> EventTypes => [typeof(CustomerRegistered), typeof(CustomerRenamed), typeof(CustomerRemoved)];

    public ReadModelKind Kind => kind;

    const string CaptureDeclaration = """
        capture CustomersCapture
          source api
            api Customers
            route /customers
            poll 1m
          key id
          append CustomerRenamed
            when added
            Name = $.name
          append CustomerRenamed
            when name
            Name = $.name
        """;

    public ObserverId ObserverId => kind == ReadModelKind.Projection ? _projection!.Id.Value : _reducer!.Id.Value;

    /// <summary>
    /// Gets the name of the operation the service records for an upsert.
    /// </summary>
    public string UpsertOperation => grpc ? "Put" : "PUT";

    /// <summary>
    /// Gets the name of the operation the service records for a removal.
    /// </summary>
    public string RemoveOperation => grpc ? "Delete" : "DELETE";

    /// <summary>
    /// Gets the name of the operation the service records for a read.
    /// </summary>
    public string ReadOperation => grpc ? "Get" : "GET";

    protected override bool ShouldBootstrap => ChronicleFixture.Options.Mode == ChronicleRuntimeMode.InProcess;

    /// <summary>
    /// Starts the service, registers it with the event store and registers what stores the state in it.
    /// </summary>
    /// <param name="replayable">Whether the state can be replayed.</param>
    /// <returns>Awaitable task.</returns>
    public async Task Start(bool replayable = true)
    {
        await StartService();
        await RegisterService();
        await RegisterReadModel(replayable);
    }

    public async Task StartService()
    {
        Service = new InProcessExternalService(grpc);
        await Service.Start();
    }

    public Task RegisterService() => EventStore.ExternalServices.Register(CustomersService.Name, builder =>
    {
        if (grpc)
        {
            builder.Grpc(Service.Url)
                .WithGrpcDescriptorSet(ProtobufWire.DescriptorSet())
                .AllowWrites()
                .GrpcUpsert("Put", "customers.Customers/Put", "id")
                .GrpcRemove("Delete", "customers.Customers/Delete", "id")
                .GrpcRead("Get", "customers.Customers/Get", "id");
        }
        else
        {
            builder.Http(Service.Url)
                .AllowWrites()
                .HttpUpsert("Put", HttpMethod.Put, "/customers/{key}")
                .HttpRemove("Delete", HttpMethod.Delete, "/customers/{key}", _ => _.WithoutBody())
                .HttpRead("Get", HttpMethod.Get, "/customers/{key}");
        }
    });

    public async Task RegisterReadModel(bool replayable = true)
    {
        if (kind == ReadModelKind.Projection)
        {
            _projection = replayable
                ? await EventStore.Projections.Register<CustomerProjection>()
                : await EventStore.Projections.Register<NonReplayableCustomerProjection>();
            await _projection.WaitTillSubscribed();
            await _projection.WaitTillActive();
        }
        else
        {
            if (replayable)
            {
                await EventStore.ReadModels.Register<CustomerState>();
                _reducer = await EventStore.Reducers.Register<CustomerReducer, CustomerState>();
            }
            else
            {
                await EventStore.ReadModels.Register<NonReplayableCustomerState>();
                _reducer = await EventStore.Reducers.Register<NonReplayableCustomerReducer, NonReplayableCustomerState>();
            }

            await _reducer.WaitTillSubscribed();
            await _reducer.WaitTillActive();
        }
    }

    /// <summary>
    /// Tries to register a read model that cannot be stored in the service.
    /// </summary>
    /// <returns>The reason registering it is refused.</returns>
    public async Task<string> ReasonRegisteringProtectedReadModelIsRefused()
    {
        var error = kind == ReadModelKind.Projection
            ? await Catch.Exception(EventStore.Projections.Register<ProtectedCustomerProjection>)
            : await Catch.Exception(async () =>
            {
                await EventStore.ReadModels.Register<ProtectedCustomerState>();
                await EventStore.Reducers.Register<ProtectedCustomerReducer, ProtectedCustomerState>();
            });
        return error?.ToString() ?? string.Empty;
    }

    /// <summary>
    /// Registers and starts a capture that polls the customers of the service and appends a rename for every name that changed.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public async Task StartCapture()
    {
        var captures = ((IChronicleServicesAccessor)EventStore.Connection).Services.Captures;
        _captureId = Guid.NewGuid();
        var saved = await captures.SaveCapture(new() { EventStore = EventStore.Name, Id = _captureId, Declaration = CaptureDeclaration });
        saved.IsSuccess.ShouldBeTrue();
        await RunCaptureCycle();
    }

    /// <summary>
    /// Has the capture poll the service now, which starting it does.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public async Task RunCaptureCycle()
    {
        var captures = ((IChronicleServicesAccessor)EventStore.Connection).Services.Captures;
        await captures.StopCapture(new() { EventStore = EventStore.Name, CaptureId = _captureId });
        var started = await captures.StartCapture(new() { EventStore = EventStore.Name, CaptureId = _captureId });
        started.IsSuccess.ShouldBeTrue();
    }

    public async Task<string[]> FailureReasons()
    {
        var failed = await EventStore.FailedPartitions.GetFailedPartitionsFor(new ObserverId(ObserverId.Value));
        return [.. failed.SelectMany(_ => _.Attempts.Select(attempt => attempt.Messages.FirstOrDefault() ?? string.Empty))];
    }

    public async Task<EventSequenceNumber> Append(object @event)
    {
        var result = await EventStore.EventLog.Append(Source, @event);
        return result.SequenceNumber;
    }

    public async Task WaitUntilObserved(EventSequenceNumber sequenceNumber)
    {
        if (kind == ReadModelKind.Projection)
        {
            await _projection!.WaitTillReachesEventSequenceNumber(sequenceNumber);
        }
        else
        {
            await _reducer!.WaitTillReachesEventSequenceNumber(sequenceNumber);
        }
    }

    /// <summary>
    /// Asks Chronicle for the read model, which is stored in the service and not by Chronicle.
    /// </summary>
    /// <returns>The reason it is refused.</returns>
    public async Task<string> ReasonServingTheReadModelIsRefused()
    {
        var error = kind == ReadModelKind.Projection
            ? await Catch.Exception(() => EventStore.ReadModels.GetInstanceById<CustomerProjection>(Source))
            : await Catch.Exception(() => EventStore.ReadModels.GetInstanceById<CustomerState>(Source));
        return error?.ToString() ?? string.Empty;
    }

    /// <summary>
    /// Gets the name of the customer the service holds.
    /// </summary>
    /// <returns>The name, or null when the service holds no such customer.</returns>
    public string? NameHeldByService()
    {
        if (!Service.State.TryGetValue(Source.Value, out var stored)) return null;
        using var document = JsonDocument.Parse(stored);
        var root = document.RootElement;
        var name = grpc ? "2" : "name";
        return root.EnumerateObject().FirstOrDefault(_ => string.Equals(_.Name, name, StringComparison.OrdinalIgnoreCase)).Value is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
    }

    public Task<JobId> RequestReplay() => kind == ReadModelKind.Projection
        ? EventStore.Projections.Replay(_projection!.Id)
        : EventStore.Reducers.Replay(_reducer!.Id);

    public async Task Replay() => await EventStore.WaitTillReplayed(await RequestReplay());

    public async Task<bool> IsObserverReplayable()
    {
        var observers = ((IChronicleServicesAccessor)EventStore.Connection).Services.Observers;
        var all = await observers.GetObservers(new() { EventStore = EventStore.Name, Namespace = EventStore.Namespace });
        return all.Single(_ => _.Id == ObserverId.Value).IsReplayable;
    }

    protected override async Task OnDisposeAsync()
    {
        if (Service is not null) await Service.DisposeAsync();
        await base.OnDisposeAsync();
    }
}
