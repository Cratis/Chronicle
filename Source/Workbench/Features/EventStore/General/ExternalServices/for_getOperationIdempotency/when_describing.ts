// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ExternalServiceEndpointType, ExternalServiceOperationIdempotency, ExternalServiceOperationRole } from 'Features/Contracts/ExternalServices';
import { describeOperationIdempotency, isIdempotent } from '../getOperationIdempotency';

const http = ExternalServiceEndpointType.http;
const grpc = ExternalServiceEndpointType.grpc;
const upsert = ExternalServiceOperationRole.upsert;
const unspecified = ExternalServiceOperationIdempotency.unspecified;

describe('when describing an http write that states nothing', () => {
    it('should follow the verb for a put', () => describeOperationIdempotency(http, upsert, 'PUT', unspecified).should.equal('byVerbIdempotent'));
    it('should follow the verb for a delete', () => describeOperationIdempotency(http, ExternalServiceOperationRole.remove, 'DELETE', unspecified).should.equal('byVerbIdempotent'));
    it('should follow the verb for a lower case put', () => describeOperationIdempotency(http, upsert, 'put', unspecified).should.equal('byVerbIdempotent'));
    it('should follow the verb for a post', () => describeOperationIdempotency(http, upsert, 'POST', unspecified).should.equal('byVerbNotIdempotent'));
    it('should follow the verb for a patch', () => describeOperationIdempotency(http, upsert, 'PATCH', unspecified).should.equal('byVerbNotIdempotent'));
    it('should treat the stored value of a service from before the field as not stated', () => describeOperationIdempotency(http, upsert, 'PUT', undefined).should.equal('byVerbIdempotent'));
});

describe('when describing an http write that states idempotency', () => {
    it('should let idempotent win over a post', () => describeOperationIdempotency(http, upsert, 'POST', ExternalServiceOperationIdempotency.idempotent).should.equal('idempotent'));
    it('should let not idempotent win over a put', () => describeOperationIdempotency(http, upsert, 'PUT', ExternalServiceOperationIdempotency.notIdempotent).should.equal('notIdempotent'));
});

describe('when describing a grpc write', () => {
    it('should not be idempotent when it states nothing', () => describeOperationIdempotency(grpc, upsert, 'customers.Customers/Put', unspecified).should.equal('notIdempotent'));
    it('should be idempotent when stated', () => describeOperationIdempotency(grpc, upsert, 'customers.Customers/Put', ExternalServiceOperationIdempotency.idempotent).should.equal('idempotent'));
});

describe('when describing a read', () => {
    it('should always be safe to repeat', () => describeOperationIdempotency(http, ExternalServiceOperationRole.read, 'POST', unspecified).should.equal('notApplicable'));
});

describe('when deciding whether a description is idempotent', () => {
    it('should accept the idempotent ones', () => ['idempotent', 'byVerbIdempotent', 'notApplicable'].every(_ => isIdempotent(_ as never)).should.be.true);
    it('should refuse the others', () => ['notIdempotent', 'byVerbNotIdempotent'].some(_ => isIdempotent(_ as never)).should.be.false);
});
