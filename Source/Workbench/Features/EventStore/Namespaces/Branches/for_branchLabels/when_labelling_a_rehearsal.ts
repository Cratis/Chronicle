// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import strings from 'Strings';
import { getBranchKindLabel, getForkPointLabel, getGraceEndsLabel, getLeaseLabel, getOriginLabel } from '../branchLabels';
import { aRehearsal } from './given/branches';

const branchStrings = strings.eventStore.namespaces.branches;

describe('when labelling a rehearsal', () => {
    const rehearsal = aRehearsal();

    it('should call it a rehearsal', () => getBranchKindLabel(rehearsal.kind).should.equal(branchStrings.kinds.rehearsal));
    it('should name production as its origin', () => getOriginLabel(rehearsal).should.equal(branchStrings.main));
    it('should say it has no fork point rather than show the number the kernel reports', () => getForkPointLabel(rehearsal).should.equal(branchStrings.notAvailable));
    it('should say it has no lease rather than show the largest date', () => getLeaseLabel(rehearsal).should.equal(branchStrings.noLease));
    it('should say it has no grace period', () => getGraceEndsLabel(rehearsal).should.equal(branchStrings.noLease));
});
