// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// The exception that is thrown when a call a sink makes to an external service fails.
/// </summary>
/// <param name="service">The name of the external service.</param>
/// <param name="operation">The name of the operation.</param>
/// <param name="reason">Why it failed.</param>
/// <param name="innerException">The optional inner exception.</param>
public class ExternalServiceCallFailed(string service, string operation, string reason, Exception? innerException = null)
    : Exception($"The operation '{operation}' of the external service '{service}' failed: {reason}", innerException);
