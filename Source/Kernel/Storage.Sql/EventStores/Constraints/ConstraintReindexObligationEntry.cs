// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Constraints;

/// <summary>
/// Represents the row of an obligation to rebuild constraint indexes.
/// </summary>
public class ConstraintReindexObligationEntry
{
    /// <summary>
    /// Gets or sets the identifier of the obligation.
    /// </summary>
    [Key]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the names of the constraints as JSON.
    /// </summary>
    public string Constraints { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the definitions the constraints had before they changed as JSON.
    /// </summary>
    public string Previous { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the indexes that no longer need a rebuild to be started as JSON.
    /// </summary>
    public string Covered { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets when the obligation was created.
    /// </summary>
    public DateTimeOffset Created { get; set; }
}
