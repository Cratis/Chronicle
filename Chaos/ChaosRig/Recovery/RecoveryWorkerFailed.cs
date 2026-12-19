// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// The exception that is thrown when a recovery worker cannot serve its parent process.
/// </summary>
/// <param name="message">The reason the worker could not be used.</param>
internal sealed class RecoveryWorkerFailed(string message) : Exception(message);
