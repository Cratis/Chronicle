// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// The base of the exceptions that are thrown when a read model's times of day cannot be kept as text.
/// </summary>
/// <param name="message">The reason, written for the developer of the application.</param>
public abstract class CannotKeepTimesOfDayAsText(string message) : Exception(message);
