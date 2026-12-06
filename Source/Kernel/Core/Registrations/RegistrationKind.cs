// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Registrations.Telemetry;

/// <summary>The kind of artifact being registered.</summary>
public enum RegistrationKind
{
    /// <summary>Event types.</summary>
    EventTypes = 0,

    /// <summary>Event constraints.</summary>
    Constraints = 1,

    /// <summary>Read models.</summary>
    ReadModels = 2,

    /// <summary>Projections.</summary>
    Projections = 3,

    /// <summary>Reactors.</summary>
    Reactors = 4,

    /// <summary>Reducers.</summary>
    Reducers = 5
}
