// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import strings from 'Strings';
import { getBranchStatusLabel, getLifecycleEventLabel } from '../branchLabels';
import { BranchStatus } from 'Features/Concepts/Branches';

const branchStrings = strings.eventStore.namespaces.branches;

describe('when labelling a lifecycle event', () => {
    it('should name a merge', () => getLifecycleEventLabel('BranchMerged').should.equal(branchStrings.events.BranchMerged));
    it('should name a registration', () => getLifecycleEventLabel('RehearsalRegistered').should.equal(branchStrings.events.RehearsalRegistered));
    it('should keep an event type this version does not know', () => getLifecycleEventLabel('BranchRebased').should.equal('BranchRebased'));
    it('should not mistake an unknown status for a known one', () => getBranchStatusLabel(42 as BranchStatus).should.equal(branchStrings.statuses.unknown));
});
