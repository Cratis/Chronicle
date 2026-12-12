// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { BranchStatus } from 'Features/Concepts/Branches';
import { branchEventsPath, branchReadModelsPath, isBrowsable } from '../../branchPaths';
import { aBranchOfTheRehearsal } from '../../for_branchLabels/given/branches';

describe('when building the paths and the branch is open', () => {
    const expired = Object.assign(aBranchOfTheRehearsal(), { status: BranchStatus.expired });

    it('should browse the events in the namespace the branch is addressed as', () =>
        branchEventsPath('shop', aBranchOfTheRehearsal())!.should.equal('/event-store/shop/tenant-a~staging~abcdefghij/sequences'));
    it('should browse the read models in the namespace the branch is addressed as', () =>
        branchReadModelsPath('shop', aBranchOfTheRehearsal())!.should.equal('/event-store/shop/tenant-a~staging~abcdefghij/read-models'));
    it('should still browse a branch that expired, which is kept read-only through its grace period', () => isBrowsable(expired).should.be.true);
    it('should escape an event store name that is not a path segment', () =>
        branchEventsPath('my shop/eu', aBranchOfTheRehearsal())!.should.equal('/event-store/my%20shop%2Feu/tenant-a~staging~abcdefghij/sequences'));
});
