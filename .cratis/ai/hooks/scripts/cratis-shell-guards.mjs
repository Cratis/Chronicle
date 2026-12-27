// cratis-ai-managed: hooks/scripts/cratis-shell-guards.mjs
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { spawn } from 'node:child_process';
import { statSync } from 'node:fs';
import { join } from 'node:path';

const guards = ['cratis-guard-store-mutations.sh', 'cratis-guard-secrets.sh', 'cratis-guard-pr-body.sh', 'cratis-guard-shell-writes.sh'];
const outputLimit = 64 * 1024;
const budgetExceeded = 'Guard budget exceeded.';

// A detached POSIX child owns its process group. Clean that group even when the leader exits
// with descendants holding its pipes. No external timeout binary (macOS has none) is required.
function runGuard(script, input, cwd, executable, timeoutMs) {
    return new Promise(resolveResult => {
        let stdout = '', stderr = '', failure = '', closed = false, cleaned = false;
        let code = null, signal = null, stopping = false, escalation, reapDeadline;
        const child = spawn(executable, [script], { cwd, detached: true, stdio: ['pipe', 'pipe', 'pipe'] });
        const finish = () => {
            if (!closed || !cleaned) return;
            clearTimeout(deadline);
            clearTimeout(escalation);
            clearTimeout(reapDeadline);
            resolveResult({ code, signal, stdout, stderr, failure });
        };
        const killGroup = signalName => {
            if (!child.pid) return false;
            try { process.kill(-child.pid, signalName); return true; }
            catch (error) {
                if (error.code !== 'ESRCH') failure ||= 'Could not stop guard process group.';
                return false;
            }
        };
        const stop = () => {
            if (stopping) return;
            stopping = true;
            clearTimeout(deadline);
            if (!killGroup('SIGTERM')) { cleaned = true; finish(); return; }
            escalation = setTimeout(() => {
                killGroup('SIGKILL');
                cleaned = true;
                finish();
                // A failed reap is unknown, never permission to execute the pending tool.
                if (!closed) reapDeadline = setTimeout(() => {
                    failure ||= 'Guard did not close after termination.';
                    child.stdout.destroy(); child.stderr.destroy(); child.stdin.destroy();
                    child.unref(); closed = true; finish();
                }, 500);
            }, 500);
        };
        const deadline = setTimeout(() => { failure = 'Guard deadline exceeded.'; stop(); }, timeoutMs);
        child.on('error', () => { failure ||= 'Guard spawn failed.'; closed = true; stop(); finish(); });
        child.on('exit', (status, termination) => { code = status; signal = termination; stop(); });
        child.on('close', () => { closed = true; finish(); });
        const collect = (stream, append) => stream.on('data', chunk => {
            append(chunk.toString());
            if (Buffer.byteLength(stdout) + Buffer.byteLength(stderr) > outputLimit) {
                stdout = ''; stderr = ''; failure = 'Guard output exceeded limit.'; stop();
            }
        });
        collect(child.stdout, text => { stdout += text; });
        collect(child.stderr, text => { stderr += text; });
        child.stdin.on('error', error => {
            // An early guard verdict may deliberately close stdin without consuming it. Child stdio is a pipe or a
            // socketpair depending on the platform, so the reader closing surfaces as EPIPE or ECONNRESET; the exit status decides.
            if (error.code !== 'EPIPE' && error.code !== 'ECONNRESET') { failure ||= 'Guard input failed.'; stop(); }
        });
        child.stdin.end(input);
    });
}

const isObject = value => typeof value === 'object' && value !== null && !Array.isArray(value);

// A verdict this adapter cannot read is unknown, never permission to execute the pending tool.
function readableVerdict(output) {
    const specific = isObject(output) ? output.hookSpecificOutput : null;
    return (specific === undefined || isObject(specific)) &&
        [undefined, 'approve', 'block'].includes(output.decision) &&
        [undefined, 'allow', 'deny'].includes(specific?.permissionDecision);
}

function inspectResult(result, guard, context) {
    const stderr = result.stderr.trim();
    if (result.failure || result.signal || result.code !== 0) {
        const detail = result.failure || (result.signal ? `terminated by ${result.signal}` : `exit ${result.code}`);
        return `${guard}: ${detail}${stderr ? `\n${stderr}` : ''}`;
    }
    if (stderr) context.push(stderr);
    if (!result.stdout.trim()) return;

    const output = JSON.parse(result.stdout);
    if (!readableVerdict(output)) return `${guard}: unreadable verdict.`;
    const specific = output.hookSpecificOutput;
    if (specific?.permissionDecision === 'deny' || output.decision === 'block') {
        return specific?.permissionDecisionReason || output.reason || `Blocked by ${guard}.`;
    }
    // Preserve warnings, not child allow/rewrite decisions or unsupported top-level fields.
    if (typeof output.systemMessage === 'string') context.push(output.systemMessage);
    if (typeof specific?.additionalContext === 'string') context.push(specific.additionalContext);
}

const writeGuard = 'cratis-guard-writes.sh';
const guardDeadline = totalBudgetMs => totalBudgetMs === undefined ? Infinity : performance.now() + totalBudgetMs;

async function inspectGuard(guard, input, cwd, context, options, deadline) {
    const { scriptsDirectory, executable, timeoutMs } = options;
    const remaining = deadline - performance.now();
    if (remaining <= 0) return budgetExceeded;
    const result = await runGuard(join(scriptsDirectory, guard), input, cwd, executable, Math.min(timeoutMs, remaining));
    const deadlineLimitedGuard = remaining <= timeoutMs && result.failure === 'Guard deadline exceeded.';
    if (performance.now() >= deadline || deadlineLimitedGuard) return budgetExceeded;
    return inspectResult(result, guard, context);
}

/** Run the managed guards in order against the same normalized shell-hook payload. */
export async function runShellGuards(payload, options) {
    const { scriptsDirectory, totalBudgetMs } = options;
    const deadline = guardDeadline(totalBudgetMs);
    // Preflight every guard: a missing later guard cannot be hidden by an earlier allowance.
    for (const guard of guards) {
        if (!statSync(join(scriptsDirectory, guard)).isFile()) return { denied: `Missing managed guard: ${guard}.` };
    }
    const input = JSON.stringify(payload);
    const context = [];
    for (const guard of guards) {
        const denied = await inspectGuard(guard, input, payload.cwd, context, options, deadline);
        if (denied !== undefined) return { denied };
    }
    return { context };
}

/** Return each path named by a patch header once, including move destinations. */
export function patchTargets(text) {
    const paths = new Set();
    // The harness parsers split only on LF. Codex also trims U+0085, OpenCode keeps it in the file name: that and any
    // other control character could make this path differ from the one they open, so such a header is refused.
    for (const line of text.split('\n')) {
        const match = /^[\s\u0085]*\*\*\* (?:Add File|Update File|Delete File|Move to):(.*)$/s.exec(line);
        if (!match) continue;
        const path = match[1].trim();
        if (!path || /\p{Cc}/u.test(path)) throw new Error('Malformed patch file header.');
        paths.add(path);
    }
    return [...paths];
}

/** Check the literal edit targets in order and stop at the first denial. */
export async function runWriteGuard(payload, paths, options) {
    const deadline = guardDeadline(options.totalBudgetMs);
    if (!statSync(join(options.scriptsDirectory, writeGuard)).isFile()) return { denied: `Missing managed guard: ${writeGuard}.` };
    const context = [];
    for (const file_path of paths) {
        const input = JSON.stringify({ ...payload, tool_name: 'Edit', tool_input: { file_path } });
        const denied = await inspectGuard(writeGuard, input, payload.cwd, context, options, deadline);
        if (denied !== undefined) return { denied };
    }
    return { context };
}

/** Read one complete UTF-8 hook payload from stdin, within a size limit and a deadline. */
export async function readHookInput({ limit, deadlineMs }) {
    const bytes = await new Promise((accept, reject) => {
        const chunks = [];
        let size = 0;
        const fail = error => { clearTimeout(timer); process.stdin.destroy(); reject(error); };
        const timer = setTimeout(() => fail(new Error('Input deadline exceeded.')), deadlineMs);
        process.stdin.on('data', chunk => {
            size += chunk.length;
            if (size > limit) fail(new Error('Input too large.'));
            else chunks.push(chunk);
        });
        process.stdin.once('end', () => { clearTimeout(timer); accept(Buffer.concat(chunks, size)); });
        process.stdin.once('error', fail);
    });
    return new TextDecoder('utf-8', { fatal: true, ignoreBOM: true }).decode(bytes);
}
