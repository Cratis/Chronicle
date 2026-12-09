// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import test from 'node:test';
import assert from 'node:assert/strict';
import { mkdtemp, writeFile, readFile, rm } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { pathToFileURL } from 'node:url';

const imageTag = '1.2.3-development-slim';
const olderTag = '1.2.2-development-slim';
const oldestTag = '1.2.1-development-slim';
const publishedAs = name => ({ name, images: [{ architecture: 'arm64', os: 'linux' }] });
const published = publishedAs(imageTag);

// Responses are keyed by image tag; each tag replays its list in order and repeats the last entry.
async function lookupFixture(t, responsesByTag, candidates = [imageTag]) {
    const dir = await mkdtemp(path.join(os.tmpdir(), 'previous-release-image-test-'));
    t.after(() => rm(dir, { recursive: true, force: true }));
    await writeFile(path.join(dir, 'curl'), `#!/usr/bin/env node
import { readFileSync, writeFileSync, existsSync } from 'node:fs';
const tag = process.argv[process.argv.length - 1].split('/').pop();
const countFile = process.env.LOOKUP_COUNT;
const counts = existsSync(countFile) ? JSON.parse(readFileSync(countFile, 'utf8')) : {};
const count = counts[tag] ?? 0;
counts[tag] = count + 1;
writeFileSync(countFile, JSON.stringify(counts));
const responses = (${JSON.stringify(responsesByTag)})[tag] ?? [{ status: 22 }];
const response = responses[Math.min(count, responses.length - 1)];
console.log(JSON.stringify(response.metadata));
process.exitCode = response.status;
`, { mode: 0o755 });
    const script = pathToFileURL(path.resolve('.github/scripts/resolve-previous-release-image.mjs')).href;
    const result = spawnSync(process.execPath, ['--input-type=module', '-e',
        `import { resolvePreviousReleaseImage } from ${JSON.stringify(script)};
const resolved = await resolvePreviousReleaseImage(${JSON.stringify(candidates)}, async () => {});
if (resolved === null) process.exitCode = 1; else console.log(\`resolved=\${resolved}\`);`
    ], { encoding: 'utf8', timeout: 10000, env: { ...process.env, PATH: `${dir}${path.delimiter}${process.env.PATH}`, LOOKUP_COUNT: path.join(dir, 'count') } });
    const countFile = path.join(dir, 'count');
    const attempts = JSON.parse(await readFile(countFile, 'utf8'));
    return { result, attempts };
}

const resolvedTag = result => result.stdout.match(/^resolved=(.*)$/m)?.[1];

test('Docker Hub lookup retries two curl failures before accepting a published image', async t => {
    const { result, attempts } = await lookupFixture(t, { [imageTag]: [{ status: 22 }, { status: 22 }, { status: 0, metadata: published }] });
    assert.equal(result.status, 0, result.stdout + result.stderr);
    assert.equal(attempts[imageTag], 3);
    assert.equal(resolvedTag(result), imageTag);
    assert.equal(result.stderr.match(/::warning::/g)?.length, 2);
});

test('Docker Hub lookup retries empty metadata and a mismatched tag', async t => {
    const { result, attempts } = await lookupFixture(t, { [imageTag]: [
        { status: 0, metadata: { name: imageTag, images: [] } },
        { status: 0, metadata: { ...published, name: 'wrong-tag' } },
        { status: 0, metadata: published }
    ] });
    assert.equal(result.status, 0, result.stdout + result.stderr);
    assert.equal(attempts[imageTag], 3);
    assert.equal(resolvedTag(result), imageTag);
    assert.equal(result.stderr.match(/::warning::/g)?.length, 2);
});

test('Docker Hub lookup exhausts ten curl failures and preserves the blocking error', async t => {
    const { result, attempts } = await lookupFixture(t, { [imageTag]: [{ status: 22 }] });
    assert.equal(result.status, 1);
    assert.equal(attempts[imageTag], 10);
    assert.equal(result.stderr.match(/::warning::/g)?.length, 10);
    assert.match(result.stderr, /::error::No published previous release image resolved/);
});

test('Docker Hub lookup exhausts empty image metadata and preserves the blocking error', async t => {
    const { result, attempts } = await lookupFixture(t, { [imageTag]: [{ status: 0, metadata: { name: imageTag, images: [] } }] });
    assert.equal(result.status, 1);
    assert.equal(attempts[imageTag], 10);
    assert.equal(result.stderr.match(/::warning::/g)?.length, 10);
    assert.match(result.stderr, /::error::No published previous release image resolved/);
});

test('Docker Hub lookup falls back to the newest older release whose image is published', async t => {
    const { result, attempts } = await lookupFixture(t, {
        [imageTag]: [{ status: 22 }],
        [olderTag]: [{ status: 0, metadata: { name: olderTag, images: [] } }],
        [oldestTag]: [{ status: 0, metadata: publishedAs(oldestTag) }]
    }, [imageTag, olderTag, oldestTag]);
    assert.equal(result.status, 0, result.stdout + result.stderr);
    assert.deepEqual(attempts, { [imageTag]: 10, [olderTag]: 1, [oldestTag]: 1 });
    assert.equal(resolvedTag(result), oldestTag);
    assert.match(result.stderr, /::warning::Falling back to cratis\/chronicle:/);
});

test('Docker Hub lookup fails with the newest release error when no candidate is published', async t => {
    const { result, attempts } = await lookupFixture(t, {}, [imageTag, olderTag]);
    assert.equal(result.status, 1);
    assert.deepEqual(attempts, { [imageTag]: 10, [olderTag]: 1 });
    assert.equal(resolvedTag(result), undefined);
    assert.match(result.stderr, /::error::No published previous release image resolved among 2 candidate\(s\)/);
});
