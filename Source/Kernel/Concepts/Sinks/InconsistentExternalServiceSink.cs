// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Sinks;

/// <summary>
/// The exception that is thrown when a sink definition mixes external-service metadata with another sink type, or names the external-service sink without a service.
/// </summary>
public class InconsistentExternalServiceSink() : Exception("The sink definition is inconsistent: external-service metadata requires the ExternalService sink type and the ExternalService sink type requires an external service and its operations.");
