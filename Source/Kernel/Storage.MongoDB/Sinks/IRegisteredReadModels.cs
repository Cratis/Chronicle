// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Provides the read models registered in the event store this sink belongs to.
/// </summary>
public interface IRegisteredReadModels
{
    /// <summary>Gets the registered read models.</summary>
    /// <returns>The registered read models.</returns>
    Task<IEnumerable<ReadModelDefinition>> GetAll();
}
