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

function inspectResult(result, guard, context) {
    const stderr = result.stderr.trim();
    if (result.failure || result.signal || result.code !== 0) {
        const detail = result.failure || (result.signal ? `terminated by ${result.signal}` : `exit ${result.code}`);
        return `${guard}: ${detail}${stderr ? `\n${stderr}` : ''}`;
    }
    if (stderr) context.push(stderr);
    if (!result.stdout.trim()) return;

    const output = JSON.parse(result.stdout);
    const specific = output.hookSpecificOutput;
    if (specific?.permissionDecision === 'deny' || output.decision === 'block') {
        return specific?.permissionDecisionReason || output.reason || `Blocked by ${guard}.`;
    }
    // Preserve warnings, not child allow/rewrite decisions or unsupported top-level fields.
    if (typeof output.systemMessage === 'string') context.push(output.systemMessage);
    if (typeof specific?.additionalContext === 'string') context.push(specific.additionalContext);
}

/** Run the managed guards in order against the same normalized shell-hook payload. */
export async function runShellGuards(payload, { scriptsDirectory, executable, timeoutMs, totalBudgetMs }) {
    const deadline = totalBudgetMs === undefined ? Infinity : performance.now() + totalBudgetMs;
    // Preflight every guard: a missing later guard cannot be hidden by an earlier allowance.
    for (const guard of guards) {
        if (!statSync(join(scriptsDirectory, guard)).isFile()) return { denied: `Missing managed guard: ${guard}.` };
    }
    const input = JSON.stringify(payload);
    const context = [];
    for (const guard of guards) {
        const remaining = deadline - performance.now();
        if (remaining <= 0) return { denied: budgetExceeded };
        const result = await runGuard(join(scriptsDirectory, guard), input, payload.cwd, executable, Math.min(timeoutMs, remaining));
        const deadlineLimitedGuard = remaining <= timeoutMs && result.failure === 'Guard deadline exceeded.';
        if (performance.now() >= deadline || deadlineLimitedGuard) return { denied: budgetExceeded };
        const denied = inspectResult(result, guard, context);
        if (denied !== undefined) return { denied };
    }
    return { context };
}
