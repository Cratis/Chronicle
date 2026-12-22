// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { JsonSchema } from '@cratis/components/types';
import { hasInvalidProvidedValue } from '../NullableFormat';

const schema: JsonSchema = {
    type: 'object',
    properties: {
        omitted: { type: 'string', format: 'date-time?' },
        email: { type: 'string', format: 'email' },
        website: { type: 'string', format: 'uri?' },
        amount: { type: 'number' },
    },
};

describe('when a nullable value is omitted and a provided email is invalid', () => {
    it('should report an invalid value', () => hasInvalidProvidedValue({ email: 'not-an-email' }, schema).should.be.true);
});

describe('when a nullable value is omitted and a provided nullable uri is invalid', () => {
    it('should report an invalid value', () => hasInvalidProvidedValue({ website: 'nowhere' }, schema).should.be.true);
});

describe('when a provided number is not a number', () => {
    it('should report an invalid value', () => hasInvalidProvidedValue({ amount: 'many' }, schema).should.be.true);
});

describe('when a nullable value is omitted and every provided value is valid', () => {
    it('should report no invalid value', () =>
        hasInvalidProvidedValue({ omitted: null, email: 'someone@example.com', website: 'https://example.com', amount: 42 }, schema).should.be.false);
});
