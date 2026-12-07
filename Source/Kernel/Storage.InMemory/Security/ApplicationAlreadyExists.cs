// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ApplicationId = Cratis.Chronicle.Concepts.Security.ApplicationId;

namespace Cratis.Chronicle.Storage.InMemory.Security;

/// <summary>
/// The exception that is thrown when a different application already holds the requested ID.
/// </summary>
/// <param name="id">The application's unique identifier.</param>
public sealed class ApplicationAlreadyExists(ApplicationId id) : Exception($"A different application with ID '{id}' already exists.");
