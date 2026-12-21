// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Confidentiality;
using Cratis.Chronicle.Schemas;
using Cratis.Serialization;
using Cratis.Types;

namespace Cratis.Chronicle.Testing.Events;

/// <summary>Creates the same schema generator for scenarios and store-free folds.</summary>
internal static class TestingSchemaGenerator
{
    /// <summary>Creates a generator for the discovered schema metadata providers.</summary>
    /// <param name="artifacts">The available artifacts.</param>
    /// <param name="activator">The metadata provider activator.</param>
    /// <param name="namingPolicy">The schema naming policy.</param>
    /// <param name="universe">The optional polymorphic type discovery snapshot.</param>
    /// <returns>The schema generator.</returns>
    internal static JsonSchemaGenerator Create(IClientArtifactsProvider artifacts, IClientArtifactsActivator activator, INamingPolicy namingPolicy, ITypes? universe) => new(
        new ComplianceMetadataResolver(
            new KnownInstancesOf<ICanProvideComplianceMetadataForType>(Activate<ICanProvideComplianceMetadataForType>(artifacts.ComplianceForTypesProviders, activator)),
            new KnownInstancesOf<ICanProvideComplianceMetadataForProperty>(Activate<ICanProvideComplianceMetadataForProperty>(artifacts.ComplianceForPropertiesProviders, activator))),
        new SecurityMetadataResolver(
            new KnownInstancesOf<ICanProvideSecurityMetadataForType>(Activate<ICanProvideSecurityMetadataForType>(artifacts.SecurityForTypesProviders, activator)),
            new KnownInstancesOf<ICanProvideSecurityMetadataForProperty>(Activate<ICanProvideSecurityMetadataForProperty>(artifacts.SecurityForPropertiesProviders, activator))),
        namingPolicy,
        universe is null ? null : DerivedTypes.For(universe));

    static T[] Activate<T>(IEnumerable<Type> artifactTypes, IClientArtifactsActivator activator)
        where T : class =>
        artifactTypes.Select(type =>
        {
            var activated = activator.ActivateNonDisposable<T>(type);
            if (activated.TryGetException(out var error))
            {
                throw new ClientArtifactActivationFailed(type, error);
            }
            return activated.GetResult();
        }).ToArray();
}
