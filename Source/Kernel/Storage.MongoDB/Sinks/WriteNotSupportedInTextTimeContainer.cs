// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// The exception that is thrown when a kind of write that cannot carry the reserved index hint is sent to a container holding times of day as text.
/// </summary>
/// <param name="type">The kind of write.</param>
public class WriteNotSupportedInTextTimeContainer(WriteModelType type)
    : Exception($"A write of kind '{type}' is not supported in a container that holds times of day as text.");
