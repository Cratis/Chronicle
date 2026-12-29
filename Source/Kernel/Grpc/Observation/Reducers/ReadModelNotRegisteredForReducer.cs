// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Services.Observation.Reducers;

/// <summary>
/// The exception that is thrown when a reducer is registered for a read model the kernel does not know.
/// </summary>
/// <param name="readModel">The identifier of the read model that is not registered.</param>
public class ReadModelNotRegisteredForReducer(ReadModelIdentifier readModel) : Exception($"The read model '{readModel}' is not registered in the kernel. Register the read model before registering a reducer for it.");
