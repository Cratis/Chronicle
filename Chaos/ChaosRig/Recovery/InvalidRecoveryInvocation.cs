// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// The exception that is thrown when the recovery command receives invalid arguments.
/// </summary>
/// <param name="message">The reason the invocation was rejected.</param>
internal sealed class InvalidRecoveryInvocation(string message) : ArgumentException(message);
