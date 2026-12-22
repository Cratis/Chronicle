// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Serialization;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Represents an implementation of <see cref="IEventSerializer"/>.
/// </summary>
/// <remarks>
/// The serializer holds the <see cref="IEventTypes"/> registry of the event store for the current dependency-injection
/// scope, so it is scoped. Chronicle's service registration replaces any earlier registration of it, and the
/// <see cref="ScopedAttribute"/> makes convention binding agree when it is the only registration. Event stores created by
/// <see cref="IChronicleClient"/> own a serializer directly instead of resolving one from the root provider.
/// </remarks>
[Scoped]
public class EventSerializer : IEventSerializer
{
    /// <summary>
    /// The options derived from the common ones, shared by every event store using the same common options. An options
    /// instance builds, and keeps, its own type metadata and member accessors for every type it serializes, so one per
    /// event store repeated that work, and held its code, once for every namespace.
    /// </summary>
    static readonly ConditionalWeakTable<JsonSerializerOptions, JsonSerializerOptions> _sharedOptions = new();

    readonly ICanProvideAdditionalEventInformation[] _additionalEventInformationProviders;
    readonly IEventTypes _eventTypes;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventSerializer"/> class.
    /// </summary>
    /// <param name="clientArtifacts">Optional <see cref="IClientArtifactsProvider"/> for the client artifacts.</param>
    /// <param name="artifactActivator"><see cref="IServiceProvider"/> for resolving instances.</param>
    /// <param name="eventTypes"><see cref="IEventTypes"/> for resolving event types.</param>
    /// <param name="serializerOptions">The common <see creF="JsonSerializerOptions"/>.</param>
    /// <param name="derivedTypes"><see cref="IDerivedTypes"/> for serializing polymorphic event content adorned with <see cref="DerivedTypeAttribute"/>. Defaults to the derived types of the current type universe.</param>
    public EventSerializer(
        IClientArtifactsProvider clientArtifacts,
        IClientArtifactsActivator artifactActivator,
        IEventTypes eventTypes,
        JsonSerializerOptions serializerOptions,
        IDerivedTypes? derivedTypes = null)
    {
        _eventTypes = eventTypes;
        SerializerOptions = derivedTypes is null
            ? _sharedOptions.GetValue(serializerOptions, common => CreateOptions(common, null))
            : CreateOptions(serializerOptions, derivedTypes);

        var providers = new List<ICanProvideAdditionalEventInformation>();
        foreach (var providerType in clientArtifacts.AdditionalEventInformationProviders)
        {
            var activated = artifactActivator.ActivateNonDisposable<ICanProvideAdditionalEventInformation>(providerType);
            if (activated.IsSuccess && activated.GetResult() is not null)
            {
                providers.Add(activated.GetResult());
            }
        }

        _additionalEventInformationProviders = [.. providers];
    }

    /// <summary>
    /// Gets the <see cref="JsonSerializerOptions"/> events are serialized with.
    /// </summary>
    internal JsonSerializerOptions SerializerOptions { get; }

    /// <inheritdoc/>
    public Task<object> Deserialize(Type type, JsonObject json) =>
        Task.FromResult(EventTypesInScope.Use(_eventTypes, () => json.Deserialize(type, SerializerOptions)!));

    /// <inheritdoc/>
    public Task<JsonObject> Serialize(object @event)
    {
        var eventAsJson = EventTypesInScope.Use(_eventTypes, () => (JsonSerializer.SerializeToNode(@event, SerializerOptions) as JsonObject)!);

        if (_additionalEventInformationProviders.Length == 0)
        {
            return Task.FromResult(eventAsJson);
        }

        return ProvideAdditionalInformationFor(eventAsJson);
    }

    /// <inheritdoc/>
    public Task<object> Deserialize(AppendedEvent @event)
    {
        // Content is already deserialized to the correct type
        return Task.FromResult(@event.Content);
    }

    static JsonSerializerOptions CreateOptions(JsonSerializerOptions common, IDerivedTypes? derivedTypes)
    {
        var options = new JsonSerializerOptions(common)
        {
            PropertyNameCaseInsensitive = true,
            Converters =
            {
                new EventRedactedConverters()
            }
        };

        // Ensure polymorphic event content (properties typed as a base/abstract type with [DerivedType]
        // subtypes) round-trips with its discriminator. The common options may not carry the derived-type
        // converter depending on when they were configured, so add it here when missing - otherwise the
        // discriminator and concrete subtype properties are dropped and the value serializes as its base type.
        if (!options.Converters.Any(converter => converter is DerivedTypeJsonConverterFactory))
        {
            options.Converters.Add(new DerivedTypeJsonConverterFactory(derivedTypes ?? TypeUniverse.CurrentDerivedTypes()));
        }

        return options;
    }

    async Task<JsonObject> ProvideAdditionalInformationFor(JsonObject eventAsJson)
    {
        foreach (var provider in _additionalEventInformationProviders)
        {
            await provider.ProvideFor(eventAsJson).ConfigureAwait(false);
        }

        return eventAsJson;
    }
}
