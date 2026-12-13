// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// The exception that is thrown when an implementation does not provide access to the observer service for a caught-up wait.
/// </summary>
/// <param name="implementation">The implementation on which the wait is unsupported.</param>
public class ProjectionCaughtUpWaitNotSupported(Type implementation)
    : Exception($"Projection caught-up waits are not supported by '{implementation.FullName}'.");
