// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { JsonSchema } from '@cratis/components/types';
import { baseFormat, hasMissingRequiredValue, stripNullableFormats } from '../NullableFormat';

const schemaWith = (format?: string): JsonSchema => ({ type: 'object', properties: { value: { type: 'string', format } } });

for (const format of ['?', 'date-time?', 'guid?']) {
    describe(`when the property has the nullable format '${format}'`, () => {
        it('should accept a null value', () => hasMissingRequiredValue({ value: null }, schemaWith(format)).should.be.false);
        it('should accept an omitted value', () => hasMissingRequiredValue({}, schemaWith(format)).should.be.false);
    });
}

for (const format of [undefined, 'date-time']) {
    describe(`when the property has the non nullable format '${format}'`, () => {
        it('should require a value', () => hasMissingRequiredValue({ value: null }, schemaWith(format)).should.be.true);
    });
}

describe('when stripping the nullable marker', () => {
    it('should keep the base format', () => stripNullableFormats(schemaWith('date-time?')).properties!.value.format!.should.equal('date-time'));
    it('should leave no format for a bare marker', () => (baseFormat('?') === undefined).should.be.true);
});
