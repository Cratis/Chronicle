// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Registrations.Telemetry;

namespace Cratis.Chronicle.Registrations;

/// <summary>Scopes a kind-specific attribution marker to one outgoing grain call.</summary>
internal readonly struct RegistrationRoute : IDisposable
{
    /// <summary>The request-context entry used for registration attribution.</summary>
    internal const string Key = "Cratis.Chronicle.RegistrationRoute";

    readonly object? _previous;

    RegistrationRoute(string? marker)
    {
        _previous = RequestContext.Get(Key);
        Set(marker);
    }

    /// <summary>The origin of the registration.</summary>
    internal enum Origin
    {
        /// <summary>No known route.</summary>
        None = 0,

        /// <summary>A client submission.</summary>
        Client = 1,

        /// <summary>Deferred application by the inbox worker.</summary>
        Deferred = 2
    }

    /// <inheritdoc/>
    public void Dispose() => Set(_previous);

    /// <summary>Reads the marker if it matches the specified kind.</summary>
    /// <param name="kind">The receiving kind.</param>
    /// <returns>The marker origin, or none.</returns>
    internal static Origin For(RegistrationKind kind)
    {
        if (RequestContext.Get(Key) is not string marker)
        {
            return Origin.None;
        }

        var (client, deferred) = Markers(kind);
        if (marker == client)
        {
            return Origin.Client;
        }

        return marker == deferred ? Origin.Deferred : Origin.None;
    }

    /// <summary>Sets the outgoing marker and saves its previous value.</summary>
    /// <param name="origin">The outgoing origin.</param>
    /// <param name="kind">The outgoing kind.</param>
    /// <returns>The scope that restores the previous value.</returns>
    internal static RegistrationRoute Enter(Origin origin, RegistrationKind kind)
    {
        var (client, deferred) = Markers(kind);
        return new(origin switch
        {
            Origin.Client => client,
            Origin.Deferred => deferred,
            _ => null
        });
    }

    static (string? Client, string? Deferred) Markers(RegistrationKind kind) => kind switch
    {
        RegistrationKind.EventTypes => ("client:event_types", "deferred:event_types"),
        RegistrationKind.Constraints => ("client:constraints", "deferred:constraints"),
        RegistrationKind.ReadModels => ("client:read_models", "deferred:read_models"),
        RegistrationKind.Projections => ("client:projections", "deferred:projections"),
        RegistrationKind.Reactors => ("client:reactors", "deferred:reactors"),
        RegistrationKind.Reducers => ("client:reducers", "deferred:reducers"),
        _ => (null, null)
    };

    static void Set(object? value)
    {
        if (value is null)
        {
            RequestContext.Remove(Key);
        }
        else
        {
            RequestContext.Set(Key, value);
        }
    }
}
