// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Kernel;

/// <summary>
/// Lowers kernel projection declarations into the definitions the projection engine already understands.
/// </summary>
/// <remarks>
/// Kept separate from the registration that consumes it. Everything that can be got wrong about a declaration -
/// which read model it targets, what identifier it lands under, whether its scope is supported - happens
/// here, where it can be specified against a type rather than against a cluster.
/// </remarks>
public static class KernelProjectionDeclarations
{
    /// <summary>
    /// Find every kernel projection declaration among a set of types.
    /// </summary>
    /// <param name="types">The types to look through.</param>
    /// <returns>The declaring types.</returns>
    public static IEnumerable<Type> Discover(IEnumerable<Type> types) =>
        types.Where(type => !type.IsAbstract && !type.IsInterface && ReadModelTypeFor(type) is not null);

    /// <summary>
    /// Gets the read model a type declares a kernel projection for, or null when it declares none.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns>The read model type, or null.</returns>
    public static Type? ReadModelTypeFor(Type type) =>
        type.GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IKernelProjectionFor<>))
            ?.GetGenericArguments()[0];

    /// <summary>
    /// Lowers a declaration into the read model and projection definitions the engine understands.
    /// </summary>
    /// <param name="declaration">The declaring type.</param>
    /// <param name="sinkType">The <see cref="SinkTypeId"/> the read model is written to; MongoDB when not given.</param>
    /// <returns>The read model definition and the projection definitions that write to it.</returns>
    /// <exception cref="KernelProjectionWithoutIdentifier">Thrown when the declaration carries no <see cref="KernelProjectionAttribute"/>.</exception>
    /// <remarks>
    /// Kernel declarations support only namespaced materialization until decision 0014 provides global generation ownership.
    /// </remarks>
    public static (ReadModelDefinition ReadModel, IReadOnlyCollection<ProjectionDefinition> Projections) Lower(Type declaration, SinkTypeId? sinkType = null)
    {
        var readModelType = ReadModelTypeFor(declaration) ?? throw new KernelProjectionWithoutIdentifier(declaration);
        var attribute = declaration.GetCustomAttribute<KernelProjectionAttribute>() ?? throw new KernelProjectionWithoutIdentifier(declaration);

        var identifier = WellKnownKernelProjections.IdentifierFor(attribute.Id);
        var readModelIdentifier = new ReadModelIdentifier(readModelType.Name);

        var builderType = typeof(KernelProjectionBuilder<>).MakeGenericType(readModelType);
        var builder = Activator.CreateInstance(builderType, identifier, readModelIdentifier)!;

        var instance = Activator.CreateInstance(declaration)!;
        declaration
            .GetInterfaceMap(typeof(IKernelProjectionFor<>).MakeGenericType(readModelType))
            .TargetMethods
            .Single(method => method.GetParameters().Length == 1 && method.GetParameters()[0].ParameterType == typeof(IKernelProjectionBuilder<>).MakeGenericType(readModelType))
            .Invoke(instance, [builder]);

        var definitions = (IReadOnlyCollection<ProjectionDefinition>)builderType
            .GetMethod(nameof(KernelProjectionBuilder<object>.Build))!
            .Invoke(builder, [])!;

        var readModel = ReadModelDefinitionFor(readModelType, readModelIdentifier, identifier, sinkType ?? WellKnownSinkTypes.MongoDB);
        if (sinkType == WellKnownSinkTypes.SQL)
        {
            definitions = definitions.Select(definition => BindColumns(definition, readModelType, readModel.GetSchemaForLatestGeneration())).ToArray();
        }

        return (readModel, definitions);
    }

    /// <summary>Bind SQL columns to serialized names and preserve the key and source expressions.</summary>
    /// <param name="definition">The kernel projection.</param>
    /// <param name="readModel">The declared read model type.</param>
    /// <param name="schema">The serialized schema of the read model.</param>
    /// <returns>The definition with SQL destination names.</returns>
    /// <exception cref="InvalidKernelProjectionPropertyAccessor">A path lacks a CLR property.</exception>
    /// <exception cref="InvalidOperationException">The schema omits a destination.</exception>
    static ProjectionDefinition BindColumns(ProjectionDefinition definition, Type readModel, JsonSchema schema)
    {
        string Column(string path)
        {
            var type = readModel;
            var current = schema;
            var names = new List<string>();
            foreach (var segment in path.Split('.'))
            {
                var property = type.GetProperty(segment) ?? throw new InvalidKernelProjectionPropertyAccessor(readModel, path);
                var name = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(segment);
                if (!current.ActualProperties.TryGetValue(name, out var field))
                {
                    throw new InvalidOperationException($"Projection '{definition.Identifier}' cannot write '{path}'. The schema for '{readModel.Name}' lacks '{name}'.");
                }

                names.Add(name);
                current = field.ActualSchema;
                type = property.PropertyType;
            }

            return string.Join('.', names);
        }

        // KernelProjectionBuilder.BuildFor only writes destinations in initial state, From and FromEvery.
        // If the builder adds joins, children or other destinations, bind their paths here too.
        Dictionary<PropertyPath, string> Bind(IReadOnlyDictionary<PropertyPath, string> properties) =>
            properties.ToDictionary(pair => new PropertyPath(Column(pair.Key.Path)), pair => pair.Value);

        var initial = new JsonObject();
        foreach (var (path, value) in definition.InitialModelState.ToJsonObject())
        {
            initial.Add(Column(path), value?.DeepClone());
        }

        return definition with
        {
            InitialModelState = initial,
            From = definition.From.ToDictionary(pair => pair.Key, pair => pair.Value with { Properties = Bind(pair.Value.Properties) }),
            FromEvery = definition.FromEvery with { Properties = Bind(definition.FromEvery.Properties) }
        };
    }

    /// <summary>
    /// Builds the read model definition a declaration's projections write to.
    /// </summary>
    /// <param name="readModelType">The read model type.</param>
    /// <param name="identifier">The <see cref="ReadModelIdentifier"/>.</param>
    /// <param name="projection">The <see cref="ProjectionId"/> that writes it.</param>
    /// <param name="sinkType">The <see cref="SinkTypeId"/> it is written to.</param>
    /// <returns>The <see cref="ReadModelDefinition"/>.</returns>
    /// <remarks>
    /// The schema is generated from the CLR type rather than authored, which is the point of declaring these in
    /// the kernel at all - the read model and the thing that describes it cannot drift apart.
    /// </remarks>
    static ReadModelDefinition ReadModelDefinitionFor(Type readModelType, ReadModelIdentifier identifier, ProjectionId projection, SinkTypeId sinkType)
    {
        var schema = JsonSchema.FromType(readModelType);
        schema.Title = readModelType.Name;

        return new ReadModelDefinition(
            identifier,
            readModelType.Name,
            readModelType.Name,
            ReadModelOwner.Server,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            projection.Value,
            new SinkDefinition(SinkConfigurationId.None, sinkType),
            new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, schema } },
            []);
    }
}
