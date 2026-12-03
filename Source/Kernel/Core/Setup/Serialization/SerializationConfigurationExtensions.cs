// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;
using Cratis.Choreography.Serialization;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections.Json;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Properties;
using Cratis.Json;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Serialization;
using Orleans.Serialization.Cloning;
using Orleans.Serialization.Serializers;

namespace Cratis.Chronicle.Setup.Serialization;

/// <summary>
/// Extension methods for configuring serialization.
/// </summary>
public static class SerializationConfigurationExtensions
{
    static readonly IEnumerable<JsonConverter> _converters = [
        new ComplexKeyDictionaryJsonConverterFactory(),
        new EnumConverterFactory(),
        new ConceptDictionaryJsonConverterFactory(),
        new EnumerableConceptAsJsonConverterFactory(),
        new ConceptAsJsonConverterFactory(),
        new DateOnlyJsonConverter(),
        new TimeOnlyJsonConverter(),
        new TypeJsonConverter(),
        new UriJsonConverter(),
        new PointJsonConverter(),
        new LineStringJsonConverter(),
        new PolygonJsonConverter(),
        new EnumerableModelWithIdToConceptOrPrimitiveEnumerableConverterFactory(),
        new KeyJsonConverter(),
        new PropertyPathJsonConverter(),
        new PropertyPathChildrenDefinitionDictionaryJsonConverter(),
        new PropertyExpressionDictionaryConverter(),
        new FromDefinitionsConverter(),
        new JoinDefinitionsConverter(),
        new RemovedWithDefinitionsConverter(),
        new RemovedWithJoinDefinitionsConverter(),
        new JobStateConverter(),
        new JsonSchemaConverter(),
        new TypeWithObjectPropertiesJsonConverterFactory<ObserverSubscriptionJsonConverter, ObserverSubscription>(),
        new TypeWithObjectPropertiesJsonConverterFactory<ObserverSubscriberContextJsonConverter, ObserverSubscriberContext>()
    ];

    /// <summary>
    /// Configure serialization for Orleans.
    /// </summary>
    /// <param name="siloBuilder"><see cref="ISiloBuilder"/> to configure for.</param>
    /// <returns><see cref="ISiloBuilder"/> for continuation.</returns>
    public static ISiloBuilder ConfigureSerialization(this ISiloBuilder siloBuilder)
    {
        siloBuilder.ConfigureServices(ConfigureKernelSerialization);

        return siloBuilder;
    }

    /// <summary>
    /// Adds the serializer for appended events.
    /// </summary>
    /// <param name="services"><see cref="IServiceCollection"/> to add to.</param>
    /// <returns><see cref="IServiceCollection"/> for continuation.</returns>
    public static IServiceCollection AddCustomSerializers(this IServiceCollection services)
    {
        services.AddSingleton<IEventTypeSchemaCache, EventTypeSchemaCache>();
        services.AddSerializer(builder =>
        {
            builder.Services.AddSingleton<AppendedEventSerializer>();
            builder.Services.AddSingleton<IGeneralizedCodec>(provider =>
            {
                // Only the Orleans codec instance fills the cache on the deserialization path.
                var codec = ActivatorUtilities.CreateInstance<AppendedEventSerializer>(provider);
                _ = ActivatorUtilities.CreateInstance<AppendedEventSerializerMetrics>(provider, codec);
                return codec;
            });
            builder.Services.AddSingleton<IGeneralizedCopier, AppendedEventSerializer>();
            builder.Services.AddSingleton<ITypeFilter, AppendedEventSerializer>();
            builder.Services
                .AddCompleteSerializer<OneOfSerializer>()
                .AddCompleteSerializer<ConcurrencyScopesSerializer>()
                .AddCompleteSerializer<ConcurrencyScopeConjunctionsSerializer>()
                .AddCompleteSerializer<ExpandoObjectSerializer>()
                .AddLinqCollectionCopier();
            builder.Services.AddSingleton<IGeneralizedCopier, SharedInstanceCopier>();
            builder.Services.AddSingleton<ITypeFilter, CratisTypesFilter>();
            builder.Services.AddSingleton<ITypeFilter, GeneratedGenericInvokablesTypeFilter>();
        });
        return services;
    }

    /// <summary>
    /// Adds a copier for LINQ internal collection types.
    /// </summary>
    /// <param name="services"><see cref="IServiceCollection"/> to add to.</param>
    /// <returns><see cref="IServiceCollection"/> for continuation.</returns>
    public static IServiceCollection AddLinqCollectionCopier(this IServiceCollection services)
    {
        services.AddSingleton<LinqCollectionCopier>();
        services.AddSingleton<IGeneralizedCopier, LinqCollectionCopier>();
        services.AddSingleton<ITypeFilter, LinqCollectionCopier>();

        return services;
    }

    /// <summary>
    /// Add a complete serializer, convenience method when a serializer implements all the interfaces.
    /// </summary>
    /// <param name="services"><see cref="IServiceCollection"/> to add to.</param>
    /// <typeparam name="TSerializer">Type of serializer.</typeparam>
    /// <returns><see cref="IServiceCollection"/> for continuation.</returns>
    /// <remarks>
    /// Each registration is its own singleton descriptor, so <typeparamref name="TSerializer"/> is instantiated
    /// once per interface it is registered for rather than once in total. State a serializer keeps in instance
    /// fields is therefore only shared between members of the same interface - anything written from
    /// <see cref="IGeneralizedCopier"/> and read from <see cref="IGeneralizedCodec"/> lands in different
    /// objects. Put state that must be shared in its own singleton and inject it.
    /// </remarks>
    public static IServiceCollection AddCompleteSerializer<TSerializer>(this IServiceCollection services)
        where TSerializer : class, IGeneralizedCodec, IGeneralizedCopier, ITypeFilter
    {
        services.AddSingleton<TSerializer>();
        services.AddSingleton<IGeneralizedCodec, TSerializer>();
        services.AddSingleton<IGeneralizedCopier, TSerializer>();
        services.AddSingleton<ITypeFilter, TSerializer>();

        return services;
    }

    /// <summary>
    /// Let the Orleans exception codec carry Cratis exceptions between silos.
    /// </summary>
    /// <param name="services"><see cref="IServiceCollection"/> to add to.</param>
    /// <returns><see cref="IServiceCollection"/> for continuation.</returns>
    /// <remarks>
    /// The codec only serializes exception types under its supported namespace prefixes. Any other exception thrown by a
    /// grain fails to serialize, so the response never reaches the caller on the other silo, which hangs until it times out.
    /// </remarks>
    public static IServiceCollection AddExceptionSerialization(this IServiceCollection services)
    {
        services.Configure<ExceptionSerializationOptions>(options => options.SupportedNamespacePrefixes.Add("Cratis"));
        return services;
    }

    /// <summary>
    /// Registers everything the silo serializes with: the concept, appended event and OneOf serializers, the surrogates for types
    /// Orleans cannot generate a serializer for, and the JSON codec for the few types that cannot have one.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add to.</param>
    internal static void ConfigureKernelSerialization(IServiceCollection services)
    {
        // Pre-warm the global JsonSerializerOptions on this single configuration thread. Its lazy
        // initializer publishes the options instance before it has finished adding the derived-type
        // converter, so two threads racing the first access can freeze it mid-configuration — which
        // surfaces under clustering as "JsonSerializerOptions instance is read-only" when converters
        // such as TypeWithObjectPropertiesJsonConverter serialize across a silo boundary. Touching it
        // here, before any grain runs, makes the first (and only) initialization single-threaded.
        _ = Globals.JsonSerializerOptions;

        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        ApplyConverters(options);
        services.AddSingleton(options);
        services.AddConceptSerializer();
        services.AddCustomSerializers();
        services.AddExceptionSerialization();
        services.AddSerializer(
            serializerBuilder => serializerBuilder.AddJsonSerializer(
            JsonSerializedTypes.Includes,
            options));
    }

    static void ApplyConverters(JsonSerializerOptions options)
    {
        foreach (var converter in _converters)
        {
            options.Converters.Add(converter);
        }
    }
}
