// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import strings from 'Strings';
import { getBranchKindLabel, getBranchStatusLabel, getForkPointLabel, getGraceEndsLabel, getLeaseLabel, getOriginLabel } from '../branchLabels';
import { aBranchOfTheRehearsal } from './given/branches';

const branchStrings = strings.eventStore.namespaces.branches;

describe('when labelling a branch of a rehearsal', () => {
    const branch = aBranchOfTheRehearsal();

    it('should call it a branch', () => getBranchKindLabel(branch.kind).should.equal(branchStrings.kinds.branch));
    it('should name the rehearsal as its origin', () => getOriginLabel(branch).should.equal('Staging'));
    it('should show its fork point', () => getForkPointLabel(branch).should.equal('41'));
    it('should show its status', () => getBranchStatusLabel(branch.status).should.equal(branchStrings.statuses.expiring));
    it('should show when its lease runs out', () => getLeaseLabel(branch).should.equal(new Date('2026-01-01T10:00:00Z').toLocaleString()));
    it('should show when its grace period ends, after its lease', () => getGraceEndsLabel(branch).should.equal(new Date('2026-01-01T15:00:00Z').toLocaleString()));
});
