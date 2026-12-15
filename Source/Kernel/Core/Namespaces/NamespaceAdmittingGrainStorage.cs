// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Orleans.Storage;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Guards namespace-scoped grain storage against removal and recreation.</summary>
/// <param name="inner">The grain storage to guard.</param>
/// <param name="admission">The silo's admission check.</param>
/// <param name="scopeOf">Extracts the namespace scope from a grain identifier.</param>
internal sealed class NamespaceAdmittingGrainStorage(
    IGrainStorage inner,
    INamespaceStateAdmission admission,
    Func<GrainId, (EventStoreName Store, EventStoreNamespaceName Namespace)?> scopeOf) : IGrainStorage
{
    readonly ConditionalWeakTable<object, ActivationIncarnation> _activationIncarnations = new();

    /// <inheritdoc/>
    public async Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var scope = scopeOf(grainId);
        var incarnation = scope is { } key ? await admission.Require(key.Store, key.Namespace) : null;
        await inner.ReadStateAsync(stateName, grainId, grainState);
        if (scope is not null)
        {
            // Orleans reuses the state object for this activation. Do not share its incarnation with another activation.
            _activationIncarnations.AddOrUpdate(grainState, new(incarnation));
        }
    }

    /// <inheritdoc/>
    public async Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        await RequireCurrentIncarnation(grainId, grainState);
        await inner.WriteStateAsync(stateName, grainId, grainState);
    }

    /// <inheritdoc/>
    public async Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        await RequireCurrentIncarnation(grainId, grainState);
        await inner.ClearStateAsync(stateName, grainId, grainState);
    }

    async ValueTask RequireCurrentIncarnation(GrainId grainId, object grainState)
    {
        if (scopeOf(grainId) is not { } scope) return;

        var current = await admission.Require(scope.Store, scope.Namespace);
        if (current is not null &&
            _activationIncarnations.TryGetValue(grainState, out var activation) &&
            activation.Incarnation is { } captured && captured != current)
        {
            throw new NamespaceIncarnationRequiresReactivation();
        }
    }

    sealed record ActivationIncarnation(NamespaceIncarnationId? Incarnation);
}
