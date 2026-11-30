// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// Runs the real Docker/entrypoint.sh against a fake server, so the signal forwarding and the exit status
// the container reports are proven without an image. SQL storage skips the embedded mongod, and the
// port diagnostics degrade to a stub outside the image. The embedded MongoDB cases stub both MongoDB
// binaries and run all three entrypoints; their server supervision must stay in sync (see #5361).
import test from 'node:test';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { chmod, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const docker = path.resolve('Docker');
const entrypoint = path.join(docker, 'entrypoint.sh');
const entrypointNames = ['entrypoint.sh', 'local-entrypoint.sh', 'pr_entrypoint.sh'];
const deadline = 20000;

// Traps TERM like the .NET host: it logs the signal, takes a moment to drain, then exits. It started in
// the background, so SIGINT is ignored and cannot be trapped, exactly as for the real server.
// `sleep & wait` keeps the trap responsive; a foreground sleep would defer it. The loop ends on its own,
// so a failed spec never leaves a server behind.
const fakeServer = `#!/usr/bin/env bash
stop() {
  echo "$1" >> signals.log
  sleep "\${STOP_DELAY:-0.2}"
  exit "\${STOP_STATUS:-0}"
}
trap 'stop TERM' TERM
echo 'server stdout'
touch ready
if [ -n "\${EXIT_ON_ITS_OWN:-}" ]; then
  sleep 0.2
  [ -n "\${SIGNAL_PARENT_ON_EXIT:-}" ] && kill -TERM "$(cat entrypoint.pid)"
  exit "$EXIT_ON_ITS_OWN"
fi
for _ in $(seq 1 30); do
  sleep 1 &
  wait $!
done
exit 99
`;

async function writeExecutable(directory, name, contents) {
    const file = path.join(directory, name);
    await writeFile(file, contents);
    await chmod(file, 0o755);
}

async function workspace() {
    const directory = await mkdtemp(path.join(os.tmpdir(), 'chronicle-entrypoint-'));
    await writeExecutable(directory, 'Cratis.Chronicle.Server', fakeServer);
    return directory;
}

async function waitFor(file) {
    const started = Date.now();
    while (!existsSync(file)) {
        if (Date.now() - started > deadline) throw new Error(`Timed out waiting for ${file}`);
        await new Promise(resolve => setTimeout(resolve, 20));
    }
}

async function run(environment, act = async () => {}, launch = async () => [entrypoint]) {
    const directory = await workspace();
    let timer;
    try {
        const child = spawn('bash', await launch(directory), {
            cwd: directory,
            env: { ...process.env, Cratis__Chronicle__Storage__Type: 'MsSql', ...environment },
            stdio: ['ignore', 'pipe', 'pipe'],
        });
        let output = '';
        let stderr = '';
        child.stdout.on('data', chunk => { output += chunk; });
        child.stderr.on('data', chunk => { output += chunk; stderr += chunk; });
        const closed = new Promise(resolve => child.on('close', (code, signal) => resolve({ code, signal })));
        timer = setTimeout(() => child.kill('SIGKILL'), deadline);
        await writeFile(path.join(directory, 'entrypoint.pid'), String(child.pid));
        await waitFor(path.join(directory, 'ready'));
        await act(child);
        const result = await closed;
        const log = path.join(directory, 'signals.log');
        const signals = existsSync(log) ? (await readFile(log, 'utf8')).trim().split('\n') : [];
        return { ...result, signals, output, stderr };
    } finally {
        clearTimeout(timer);
        await rm(directory, { recursive: true, force: true });
    }
}

function runWithMongo(name, nofile) {
    return run({
        Cratis__Chronicle__Storage__Type: 'MongoDB',
        Cratis__Chronicle__Storage__ConnectionDetails: '',
        PATH: `.:${process.env.PATH}`,
    }, child => child.kill('SIGTERM'), async directory => {
        // Replace only the absolute executable path in a test copy; preserve any redirections.
        const source = await readFile(path.join(docker, name), 'utf8');
        await writeFile(path.join(directory, name), source.replace('/usr/bin/mongod', './mongod'));
        await writeExecutable(directory, 'mongod', `#!/usr/bin/env bash
printf '%s\\n' 'embedded mongod stdout'
touch mongo-ready
exec sleep 30
`);
        await writeExecutable(directory, 'mongosh', '#!/usr/bin/env bash\ntest -f mongo-ready\n');
        return ['-c', `
# Use the real soft limit unless the host cannot set it to the requested value.
if ! ulimit -Sn "$1" 2>/dev/null || [ "$(ulimit -n)" != "$1" ]; then
  export TEST_NOFILE="$1"
  ulimit() { printf '%s\\n' "$TEST_NOFILE"; }
  export -f ulimit
fi
exec bash "./$2"
`, 'set-nofile', String(nofile), name];
    });
}

test('forwards TERM to the server and exits with its status', async () => {
    const result = await run({}, async child => child.kill('SIGTERM'));
    assert.deepEqual(result.signals, ['TERM'], result.output);
    assert.equal(result.code, 0, result.output);
});

test('forwards INT to the server as TERM', async () => {
    const result = await run({}, async child => child.kill('SIGINT'));
    assert.deepEqual(result.signals, ['TERM'], result.output);
    assert.equal(result.code, 0, result.output);
});

test('reports a failing shutdown with the server status, not the signal', async () => {
    const result = await run({ STOP_STATUS: '3' }, async child => child.kill('SIGTERM'));
    assert.equal(result.code, 3, result.output);
});

test('keeps the server status when TERM is repeated while it drains', async () => {
    const result = await run({ STOP_DELAY: '0.6' }, async child => {
        child.kill('SIGTERM');
        await new Promise(resolve => setTimeout(resolve, 150));
        child.kill('SIGTERM');
    });
    assert.equal(result.code, 0, result.output);
});

test('exits with the server status when the server exits on its own', async () => {
    const result = await run({ EXIT_ON_ITS_OWN: '5' });
    assert.deepEqual(result.signals, [], result.output);
    assert.equal(result.code, 5, result.output);
    assert.ok(result.output.includes('server stdout'), result.output);
});

// Signal the entrypoint itself, even when a separate shell reaps the server. The signal lands
// while wait -n is waiting or as it returns; both orders must report the server's own status.
// The forwarded TERM can also reach the server before it exits, so its stop status is the same 4.
// Repeated Linux runs exercise both orders without adding sleeps to the supervision code.
test('keeps the server status when TERM arrives as the server exits', async () => {
    for (let attempt = 0; attempt < 5; attempt++) {
        const result = await run({ EXIT_ON_ITS_OWN: '4', SIGNAL_PARENT_ON_EXIT: '1', STOP_STATUS: '4' });
        assert.equal(result.code, 4, `attempt ${attempt}: ${result.output}`);
    }
});

for (const name of entrypointNames) {
    test(`${name} warns on stderr below the embedded MongoDB nofile minimum without failing`, async () => {
        const result = await runWithMongo(name, 63999);
        assert.equal(result.code, 0, result.output);
        const warnings = result.stderr.split('\n').filter(line => line.includes('--ulimit nofile='));
        assert.equal(warnings.length, 1, result.output);
        assert.match(warnings[0], /\b63999\b.*\b64000\b.*--ulimit nofile=65536:65536/, result.output);
    });

    test(`${name} keeps embedded mongod output and does not warn at the nofile minimum`, async () => {
        const result = await runWithMongo(name, 64000);
        assert.equal(result.code, 0, result.output);
        assert.doesNotMatch(result.stderr, /--ulimit nofile=/, result.output);
        assert.match(result.output, /embedded mongod stdout/, result.output);
    });
}

// Up to MongoDB cleanup, which differs because pr_entrypoint.sh always starts mongod.
function supervision(script) {
    const start = script.indexOf('server_pid=""');
    const end = script.indexOf('\nif [ "$shutdown_requested" = true ]; then', start);
    assert.ok(start >= 0 && end > start, 'supervision block not found');
    return script.slice(start, end);
}

test('local and PR entrypoints supervise the server the same way', async () => {
    const expected = supervision(await readFile(entrypoint, 'utf8'));
    for (const name of entrypointNames.slice(1)) {
        assert.equal(supervision(await readFile(path.join(docker, name), 'utf8')), expected, name);
    }
});
