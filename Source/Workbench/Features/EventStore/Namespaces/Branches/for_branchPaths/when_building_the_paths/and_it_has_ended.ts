// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { BranchStatus } from 'Features/Concepts/Branches';
import { branchEventsPath, branchReadModelsPath } from '../../branchPaths';
import { aRehearsal } from '../../for_branchLabels/given/branches';

describe('when building the paths and it has ended', () => {
    const merged = Object.assign(aRehearsal(), { status: BranchStatus.merged });
    const discarded = Object.assign(aRehearsal(), { status: BranchStatus.discarded });
    const purged = Object.assign(aRehearsal(), { status: BranchStatus.purged });

    it('should not offer the events of a merged rehearsal, which were deleted', () => (branchEventsPath('shop', merged) === undefined).should.be.true);
    it('should not offer the read models of a merged rehearsal, which were deleted', () => (branchReadModelsPath('shop', merged) === undefined).should.be.true);
    it('should not offer a discarded branch', () => (branchEventsPath('shop', discarded) === undefined).should.be.true);
    it('should not offer a purged branch', () => (branchEventsPath('shop', purged) === undefined).should.be.true);
});
