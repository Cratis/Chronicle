// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;
extern alias KernelCore;
using System.Reflection;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Testing.Compliance;
using Cratis.Traces;
using Microsoft.Extensions.Options;
using KernelConceptsNs = KernelConcepts::Cratis.Chronicle.Concepts;
using KernelConfiguration = KernelCore::Cratis.Chronicle.Configuration;
using KernelConstraints = KernelCore::Cratis.Chronicle.Events.Constraints;
using KernelEventSequences = KernelCore::Cratis.Chronicle.EventSequences;
using KernelMigrations = KernelCore::Cratis.Chronicle.EventSequences.Migrations;
using KernelSequenceConcepts = KernelConcepts::Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Testing.EventSequences;

/// <summary>
/// Factory for creating and setting up a kernel <see cref="KernelEventSequences::EventSequence"/> grain for in-process testing.
/// </summary>
/// <remarks>
/// <para>
/// The kernel grain runs in-process without a real Orleans silo. Real implementations are used for all
/// dependencies except <c language="csharp">IStorage</c> (in-memory) and <see cref="Microsoft.Extensions.Logging.ILogger{T}"/>
/// (null logger). This means constraint validation, hash calculation, event serialization, migration, and
/// compliance all run through the actual kernel code paths. Compliance encrypts <c language="csharp">[PII]</c> with the kernel's
/// real <c language="csharp">PIICompliancePropertyValueHandler</c> over an in-memory encryption key store - see
/// <see cref="InProcessCompliance"/>, whose instance must be the same one the reading side uses.
/// </para>
/// <para>
/// <b>What it deliberately does not run: observers.</b> The grain is constructed directly and its
/// <c language="csharp">OnActivateAsync</c> - which is what an Orleans silo would call - never runs, so the appended-events queue it
/// would resolve there stays unset and the enqueue after each append is a no-op. No projection, reducer or reactor
/// is ever driven by an append made here. Waiting for observer completion on the resulting append result therefore
/// throws <see cref="Observation.CannotWaitForObserverCompletion"/> rather than reporting that everything completed.
/// </para>
/// <para>
/// The unset activation state is otherwise benign: the constraint-version check resolves to
/// <see cref="InProcessConstraintsGrain"/> and is a no-op, the state-persistence interval keeps its field default,
/// and the meter passed as <see langword="null"/> is only ever dereferenced inside <c language="csharp">OnActivateAsync</c> - every
/// metrics call on the append path goes through a null-conditional scope. Adding a kernel-side use of any of these
/// outside <c language="csharp">OnActivateAsync</c> would break that, so keep this list in step with the grain.
/// </para>
/// </remarks>
internal static class InProcessEventSequence
{
    static readonly FieldInfo _storageField =
        typeof(Grain<Storage.EventSequences.EventSequenceState>)
            .GetField("_storage", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("Could not find _storage field on Grain<EventSequenceState>.");

    static readonly FieldInfo _eventSequenceKeyField =
        typeof(KernelEventSequences::EventSequence)
            .GetField("_eventSequenceKey", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("Could not find _eventSequenceKey field on EventSequence.");

    static readonly FieldInfo _eventSequenceIdField =
        typeof(KernelEventSequences::EventSequence)
            .GetField("_eventSequenceId", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("Could not find _eventSequenceId field on EventSequence.");

    static readonly FieldInfo _constraintsField =
        typeof(KernelEventSequences::EventSequence)
            .GetField("_constraints", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("Could not find _constraints field on EventSequence.");

    /// <summary>
    /// Creates and initializes a kernel <see cref="KernelEventSequences::EventSequence"/> grain ready for in-process testing.
    /// </summary>
    /// <param name="storage">The in-memory kernel storage to use.</param>
    /// <param name="eventSequenceId">The <see cref="KernelSequenceConcepts::EventSequenceId"/> the grain represents.</param>
    /// <param name="eventStoreName">The event store name.</param>
    /// <param name="namespaceName">The event store namespace name.</param>
    /// <param name="compliance">The <see cref="InProcessCompliance"/> the scenario shares, so what this grain encrypts on append is what the reading side can release.</param>
    /// <param name="timeProvider">The clock for event occurrence defaults and effect receipts.</param>
    /// <param name="json">The serializer options the schedules an append carries are stored with, the same as the scenario's scheduled appends read them with.</param>
    /// <returns>The initialized kernel <see cref="KernelEventSequences::EventSequence"/> grain.</returns>
    internal static async Task<KernelEventSequences::EventSequence> Create(
        Storage.IStorage storage,
        KernelSequenceConcepts::EventSequenceId eventSequenceId,
        KernelConceptsNs::EventStoreName eventStoreName,
        KernelConceptsNs::EventStoreNamespaceName namespaceName,
        InProcessCompliance compliance,
        TimeProvider? timeProvider = null,
        System.Text.Json.JsonSerializerOptions? json = null)
    {
        var typeFormats = new TypeFormats();
        var expandoObjectConverter = new ExpandoObjectConverter(typeFormats);

        var eventTypeMigrations = new KernelMigrations::EventTypeMigrations(storage, expandoObjectConverter);
        var eventSerializer = new KernelEventSequences::EventSerializer(
            new InMemoryKernelEventTypes(),
            expandoObjectConverter,
            Cratis.Json.Globals.JsonSerializerOptions ?? new System.Text.Json.JsonSerializerOptions());

        // The Grain base class constructor accesses RuntimeContext.Current!.ObservableLifecycle,
        // which requires a valid IGrainContext to be set as the current execution context.
        // Following the same approach as OrleansTestKit, we set a test context with a lifecycle
        // before constructing the grain, then reset it afterward.
        // The Grain constructor also resolves IGrainRuntime from ActivationServices, so we
        // must provide a service provider with IGrainRuntime registered.
        var grainLifecycle = new TestGrainLifecycle();
        var testServiceProvider = new TestServiceProvider();

        // The grain checks the constraints version on every append (to pick up constraints registered while it is
        // active). In-process there is no constraints grain, so resolve it to a no-op that reports the unset version
        // matching the grain's cached version — the check is a no-op and the injected validators stay in force.
        var runtimeGrainFactory = new InProcessGrainFactory(constraints: new InProcessConstraintsGrain());
        var grainRuntime = new TestGrainRuntime(testServiceProvider, runtimeGrainFactory);
        testServiceProvider.AddService<IGrainRuntime>(grainRuntime);

        var grainContext = new TestGrainContext
        {
            ObservableLifecycle = grainLifecycle,
            ActivationServices = testServiceProvider
        };

        KernelEventSequences::EventSequence grain;

        using (RuntimeContextScope.SetContext(grainContext))
        {
            grain = new KernelEventSequences::EventSequence(
                storage,
                new global::Cratis.Chronicle.Storage.InMemory.InMemoryReservedEventSequenceIds(),
                new KernelConstraints::ConstraintValidationFactory(storage),
                eventTypeMigrations,
                new NoOpPatternCapture(),
                null!,
                new ActivitySource<KernelEventSequences::EventSequence>(),
                compliance.Manager,
                expandoObjectConverter,
                eventSerializer,
                new KernelEventSequences::EventHashCalculator(),
                new global::Cratis.Chronicle.Storage.InMemory.InMemoryStorageErrorClassifier(),
                Options.Create(new KernelConfiguration::ChronicleOptions()),
                NullLogger<KernelEventSequences::EventSequence>.Instance,
                NullLogger<KernelEventSequences::Concurrency.ConcurrencyValidator>.Instance,
                new KernelCore::Cratis.Chronicle.EventTypes.EventTypeSchemaCache(storage),
                encryptionKeyStorage: compliance.KeyStorage,
                timeProvider: timeProvider,
                serviceProvider: ProviderWith(json));
        }

        var key = new KernelSequenceConcepts::EventSequenceKey(eventSequenceId, eventStoreName, namespaceName);
        var namespaceIncarnations = new KernelCore::Cratis.Chronicle.Namespaces.NamespaceIncarnations(storage, runtimeGrainFactory, Options.Create(new KernelConfiguration::ChronicleOptions()));
        var grainStorage = new EventSequenceGrainStorage(storage, key, namespaceIncarnations);
        await grainStorage.ReadStateAsync();
        _storageField.SetValue(grain, grainStorage);
        _eventSequenceKeyField.SetValue(grain, key);
        _eventSequenceIdField.SetValue(grain, eventSequenceId);

        var constraintFactory = new KernelConstraints::ConstraintValidationFactory(storage);
        var constraints = await constraintFactory.Create(key);
        _constraintsField.SetValue(grain, constraints);

        return grain;
    }

    static TestServiceProvider ProviderWith(System.Text.Json.JsonSerializerOptions? json)
    {
        var provider = new TestServiceProvider();
        if (json is not null) provider.AddService(json);
        return provider;
    }
}
