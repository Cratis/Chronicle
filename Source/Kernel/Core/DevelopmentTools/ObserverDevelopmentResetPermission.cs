// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.DependencyInjection;

namespace Cratis.Chronicle.DevelopmentTools;

/// <summary>
/// Explicit silo-local permission to discard a live observer during a development storage reset.
/// </summary>
[IgnoreConvention]
public sealed class ObserverDevelopmentResetPermission
{
    ObserverDevelopmentResetPermission()
    {
    }

    /// <summary>Gets the permission registered by development hosts and integration fixtures only.</summary>
    public static ObserverDevelopmentResetPermission Granted { get; } = new();
}
