// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Projections;

/// <summary>
/// Represents the recorded registrant of a projection: the application that last registered it.
/// </summary>
public class ProjectionRegistrantRow
{
    /// <summary>
    /// Gets or sets the projection identifier.
    /// </summary>
    [Key]
    [MaxLength(200)]
    public ProjectionId Id { get; set; } = ProjectionId.Unspecified;

    /// <summary>
    /// Gets or sets the registrant.
    /// </summary>
    public string Registrant { get; set; } = string.Empty;
}
