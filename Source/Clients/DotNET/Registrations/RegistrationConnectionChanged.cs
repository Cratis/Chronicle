// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Registrations;

/// <summary>
/// The exception that is thrown when the connection a registration pass started on is gone before the pass could start
/// the reactors that depend on what it registered.
/// </summary>
/// <remarks>
/// Retryable: the next attempt starts over for the current connection, so its event types are accepted there before
/// any reactor subscribes.
/// </remarks>
public class RegistrationConnectionChanged() : Exception("The connection changed during registration; registering again on the current connection.");
