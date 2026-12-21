// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describePartitions } from '../describePartitions';

describe('when describing partitions', () => {
    it('should say none when there are no partitions', () => describePartitions([], 0).should.equal('None'));
    it('should say none when the observer reports nothing', () => describePartitions(undefined, undefined).should.equal('None'));
    it('should list the partitions', () => describePartitions(['a', 'b'], 2).should.equal('a, b'));
    it('should say how many more there are when the list is cut short', () => describePartitions(['a', 'b'], 102).should.equal('a, b, 100 more'));
});
