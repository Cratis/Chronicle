// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// The exception that is thrown when a sink that has been replaced is asked to write or to open a window.
/// </summary>
/// <param name="readModel">The read model the replaced sink is for.</param>
public class SinkWasReplaced(ReadModelIdentifier readModel)
    : Exception($"The sink of read model '{readModel}' was replaced; get the current sink and try again.");
