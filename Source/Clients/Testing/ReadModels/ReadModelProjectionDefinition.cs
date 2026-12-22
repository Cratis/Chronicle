// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Text.Json;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Serialization;

namespace Cratis.Chronicle.Testing.ReadModels;

/// <summary>Builds the declared projection used by a read model fold.</summary>
/// <param name="artifacts">The available projections.</param>
/// <param name="namingPolicy">The naming policy used for projection properties.</param>
/// <param name="eventTypes">The discovered event types.</param>
/// <param name="activate">Resolves the projection activator when needed.</param>
/// <param name="jsonSerializerOptions">The serializer options.</param>
internal sealed class ReadModelProjectionDefinition(
    IClientArtifactsProvider artifacts,
    INamingPolicy namingPolicy,
    IEventTypes eventTypes,
    Func<IClientArtifactsActivator> activate,
    JsonSerializerOptions jsonSerializerOptions)
{
    /// <summary>
    /// Builds a model-bound <see cref="Contracts.Projections.ProjectionDefinition"/>, routing a
    /// <c language="csharp">[VariantOf&lt;T&gt;]</c> type through the same variant-aware build the real discovery
    /// pipeline uses.
    /// </summary>
    /// <remarks>
    /// A plain <c language="csharp">Build(modelType)</c> only reclassifies what a single type declares — it
    /// does not know a variant's siblings, so it would neither move non-entering handlers to an update-only
    /// join nor wire the mutual-exclusion <c language="csharp">RemovedWith</c> entries. Without this, a scenario
    /// for a variant read model would silently prove nothing about variant behavior: it would look like an
    /// ordinary upsert projection. Siblings and shared handlers are discovered the same way
    /// <see cref="Cratis.Chronicle.Projections.ModelBound.ModelBoundProjections"/> does, from every model-bound
    /// type the client artifacts provider knows about.
    /// </remarks>
    /// <param name="modelType">The model-bound read model type to build a definition for.</param>
    /// <returns>The built <see cref="Contracts.Projections.ProjectionDefinition"/>.</returns>
    internal Contracts.Projections.ProjectionDefinition BuildModelBoundDefinition(Type modelType)
    {
        var builder = new ModelBoundProjectionBuilder(namingPolicy, eventTypes);

        if (!modelType.TryGetVariantIdentity(out var identity))
        {
            return builder.Build(modelType);
        }

        var siblingVariantTypes = artifacts.ModelBoundProjections
            .Where(candidate => candidate != modelType &&
                                candidate.TryGetVariantIdentity(out var candidateIdentity) &&
                                candidateIdentity == identity)
            .ToList();

        var globalHandlerTypes = artifacts.ModelBoundProjections
            .Where(candidate => candidate.TryGetGlobalForIdentity(out var candidateIdentity) && candidateIdentity == identity)
            .ToList();

        return builder.BuildVariant(modelType, siblingVariantTypes, globalHandlerTypes);
    }

    /// <summary>Builds the fluent projection, wiring sibling variants if declared.</summary>
    /// <param name="projectionType">The projection artifact.</param>
    /// <param name="readModelType">The target read model.</param>
    /// <returns>The projection definition.</returns>
    internal Contracts.Projections.ProjectionDefinition BuildFluentProjectionDefinition(Type projectionType, Type readModelType)
    {
        var variantDeclarations = new Dictionary<Type, FluentVariantDeclaration>();
        var definition = CreateFluentDefinition(projectionType, readModelType, variantDeclarations);

        if (!variantDeclarations.TryGetValue(projectionType, out var declaration))
        {
            return definition;
        }

        // A fluent variant is told what removes it only once its siblings are known, which discovery does after
        // building every projection. Do the same for the group this projection belongs to, so entering the variant
        // moves the entity out of the others here as it does under a running kernel.
        var definitions = new Dictionary<Type, Contracts.Projections.ProjectionDefinition> { [projectionType] = definition };
        foreach (var siblingType in artifacts.Projections.Where(candidate => candidate != projectionType))
        {
            var siblingReadModelType = siblingType.GetInterface(typeof(IProjectionFor<>).Name)!.GetGenericArguments()[0];
            var siblingDeclarations = new Dictionary<Type, FluentVariantDeclaration>();
            var sibling = CreateFluentDefinition(siblingType, siblingReadModelType, siblingDeclarations);
            if (siblingDeclarations.TryGetValue(siblingType, out var siblingDeclaration) && siblingDeclaration.Identity == declaration.Identity)
            {
                variantDeclarations[siblingType] = siblingDeclaration;
                definitions[siblingType] = sibling;
            }
        }

        VariantReclassifier.CrossWireGroups(definitions, variantDeclarations);
        return definition;
    }

    Contracts.Projections.ProjectionDefinition CreateFluentDefinition(Type projectionType, Type readModelType, IDictionary<Type, FluentVariantDeclaration> variantDeclarations)
    {
        var creatorType = typeof(ProjectionDefinitionCreator<>).MakeGenericType(readModelType);
        var method = creatorType.GetMethod(nameof(ProjectionDefinitionCreator<object>.CreateAndDefine), BindingFlags.Public | BindingFlags.Static)
            ?? throw new ProjectionDefinitionBuildFailed(projectionType, new InvalidOperationException("CreateAndDefine method not found on ProjectionDefinitionCreator."));

        var result = (Monads.Catch<Contracts.Projections.ProjectionDefinition>)method.Invoke(
            null,
            [
                projectionType,
                namingPolicy,
                eventTypes,
                activate(),
                jsonSerializerOptions,
                variantDeclarations
            ])!;

        if (result.TryGetException(out var exception))
        {
            throw new ProjectionDefinitionBuildFailed(projectionType, exception);
        }

        return result.GetResult();
    }
}
