// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ExternalServiceEndpointType, ExternalServiceOperationIdempotency, ExternalServiceOperationRole } from 'Features/Contracts/ExternalServices';

/**
 * The verbs that are idempotent by definition (RFC 9110).
 */
const idempotentVerbs = ['GET', 'HEAD', 'OPTIONS', 'PUT', 'DELETE'];

/**
 * What the idempotency column shows: what is stated, or what the verb decides.
 */
export type OperationIdempotencyDescription = 'idempotent' | 'notIdempotent' | 'byVerbIdempotent' | 'byVerbNotIdempotent' | 'notApplicable';

/**
 * Describes the effective idempotency of an operation of an external service.
 * A read is always safe to repeat and states nothing. A write is what is stated; when it is not stated, an HTTP write follows its
 * verb and a gRPC write is not idempotent.
 * @param endpointType The type of the endpoint the operation belongs to.
 * @param role The role of the operation.
 * @param method The HTTP verb, or the gRPC method.
 * @param idempotency What is stated about the operation.
 * @returns The description to show.
 */
export function describeOperationIdempotency(
    endpointType: ExternalServiceEndpointType,
    role: ExternalServiceOperationRole,
    method: string,
    idempotency: ExternalServiceOperationIdempotency | undefined): OperationIdempotencyDescription {
    if (role === ExternalServiceOperationRole.read) {
        return 'notApplicable';
    }

    if (idempotency === ExternalServiceOperationIdempotency.idempotent) {
        return 'idempotent';
    }

    if (idempotency === ExternalServiceOperationIdempotency.notIdempotent) {
        return 'notIdempotent';
    }

    if (endpointType === ExternalServiceEndpointType.http) {
        return idempotentVerbs.includes((method ?? '').trim().toUpperCase()) ? 'byVerbIdempotent' : 'byVerbNotIdempotent';
    }

    return 'notIdempotent';
}

/**
 * Gets whether an operation is effectively idempotent. A service can be replayed only when every write operation a sink uses is.
 * @param description The description of the operation.
 * @returns True when repeating the operation is safe.
 */
export function isIdempotent(description: OperationIdempotencyDescription): boolean {
    return description === 'idempotent' || description === 'byVerbIdempotent' || description === 'notApplicable';
}
