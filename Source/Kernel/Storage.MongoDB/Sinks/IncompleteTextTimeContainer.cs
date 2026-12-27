// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// The exception that is thrown when a container has only one of the validator and the reserved index that mark it as holding times of day as text.
/// </summary>
/// <param name="containerName">The name of the container.</param>
public class IncompleteTextTimeContainer(string containerName)
    : Exception($"Container '{containerName}' has only one of the validator and the reserved index that mark times of day as text. Chronicle does not repair it.");
