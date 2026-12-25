# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

"""Require integration evidence for a head commit, or refresh its failed ordinary gate."""

import argparse
import importlib.util
import json
import os
from pathlib import Path
import re
import subprocess
import time

from integration_lane_exclusions import with_exclusion_summary

EVIDENCE_WORKFLOW = "requested-integration.yml"
EVIDENCE_JOB = "hot-core-gate-requested-run-integration"
GATE_WORKFLOW = "hot-core-gate.yml"
GATE_JOB = "hot-core-gate"
DETECT_JOB = "detect"
BUILD_WORKFLOW = "dotnet-build.yml"


def build_triggered(paths, root):
    """Reuse the build contract's reader and GitHub glob semantics, including exclusions."""
    spec = importlib.util.spec_from_file_location(
        "build_affecting_paths", Path(__file__).with_name("assert-build-affecting-paths.py"))
    helper = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(helper)
    patterns, ignored = helper.read_trigger_paths(root, f".github/workflows/{BUILD_WORKFLOW}")
    rules = [(pattern.startswith("!"), helper.to_regex(pattern[1:] if pattern.startswith("!") else pattern))
             for pattern in patterns]
    exclusions = [helper.to_regex(pattern) for pattern in ignored]
    for path in paths:
        included = not patterns
        for negative, expression in rules:
            if expression.match(path):
                included = not negative
        if included and not any(expression.match(path) for expression in exclusions):
            return True
    return False


def detect_build(arguments):
    """Match the PR's merge-base diff; a failed diff or unreadable filter never emits success."""
    triggered = False
    if arguments.base:
        # No rename pairing, so both the old and the new path are matched, as GitHub's filter does;
        # NUL-separated so non-ASCII paths are never quoted.
        result = subprocess.run(["git", "diff", "--no-renames", "--name-only", "-z",
                                 f"{arguments.base}...{arguments.head}"],
                                capture_output=True, text=True, check=True)
        triggered = build_triggered([path for path in result.stdout.split("\0") if path],
                                    Path(__file__).resolve().parents[2])
    message = f"build-triggered={str(triggered).lower()}"
    if output := os.environ.get("GITHUB_OUTPUT"):
        with open(output, "a", encoding="utf-8") as file:
            file.write(message + "\n")
    return True, message


def in_flight(run_or_jobs):
    """Inspect every reported status, including separate queued copies of rerun job IDs."""
    if isinstance(run_or_jobs, list):
        return any(in_flight(job) for job in run_or_jobs)
    if not run_or_jobs:
        return False
    return (run_or_jobs.get("status", "queued") != "completed"
            or in_flight(run_or_jobs.get("jobs", [])))


def pending(subject, detail):
    """None is pending, never success: the CLI exits non-zero without an error annotation."""
    return None, f"::notice title=Waiting for {subject}::{detail} Completion refresh will re-evaluate this check."


def completed_job(job):
    """A passing conclusion is only evidence when the identified job has finished."""
    return (job.get("id") is not None and job.get("status") == "completed"
            and job.get("conclusion") in ("success", "skipped", "neutral"))


def completed_jobs(jobs):
    """Inspect every job id, never collapse matrix copies by their repeated display names."""
    return bool(jobs) and all(completed_job(job) for job in jobs)


def workflow_jobs(jobs, aggregate):
    """Scope a called workflow's evidence without including unrelated outer jobs."""
    prefix = aggregate["name"][:-len(EVIDENCE_JOB)]
    return [job for job in jobs if job["name"].startswith(prefix)]


def requested_jobs_passed(jobs):
    """The aggregate must pass, and every job in its called workflow must be complete and passing."""
    aggregates = (job for job in jobs if is_evidence_job(job["name"]) and job.get("conclusion") == "success")
    return any(completed_jobs(workflow_jobs(jobs, aggregate)) for aggregate in aggregates)


def has_green_evidence(runs, head_sha):
    """Only the requested gate in a pull-request run for this exact commit is evidence."""
    return any(run["head_sha"] == head_sha and run["event"] == "pull_request"
               and run.get("status", "queued") == "completed"
               and requested_jobs_passed(run.get("jobs", [])) for run in runs)


def is_evidence_job(name):
    """The standalone workflow's job, or the same job called from a gate run (shown as '<caller> / <job>')."""
    return name == EVIDENCE_JOB or name.endswith(f" / {EVIDENCE_JOB}")


def integration_status(latest, head_sha, repo):
    """Tell apart a run that never started, one still running, and one that finished without passing."""
    if not latest:
        return f"No Requested Integration run has started for {head_sha}."
    url = latest.get("html_url") or f"https://github.com/{repo}/actions/runs/{latest['id']}"
    if in_flight(latest):
        return f"Requested Integration is still running for {head_sha}: {url}"
    if latest.get("conclusion") == "success":
        return f"Requested Integration finished for {head_sha} but its requested gate did not pass: {url}"
    return (f"Requested Integration ended with {latest.get('conclusion')} for {head_sha}: {url} - fix or re-run "
            "its failing jobs.")


def requested_non_hot_core(evidence, head_sha, repo, latest):
    if evidence:
        return True, f"Requested integration {evidence} passed for {head_sha}."
    return False, ("::error title=Integration requested::run-integration is set and no passing Requested "
                   f"Integration run exists for {head_sha}. {integration_status(latest, head_sha, repo)} "
                   "Integration runs automatically on each push to "
                   "a PR labeled `run-integration`; if none started for this head, push again or re-run the "
                   "latest Requested Integration run for this PR in the Actions tab. This check turns green "
                   "automatically when that run passes; remove the label and re-run this check to drop the requirement.")


def decide(*, detect, touched, dispatch, build, matrix, fork, evidence, head_sha="", repo="Cratis/Chronicle",
           run_integration=False, latest=None, ci_changed=False):
    if detect != "success":
        return False, (f"::error::Hot-core detection did not complete ({detect}), so whether this pull request "
                       "reaches the hot core is unknown. Failing closed.")
    # A pull request from a fork runs the same integration as any other once a maintainer approves its run, but it can
    # edit the workflows and scripts that vouch for it. Its own run is evidence only while it leaves them alone.
    if fork and ci_changed and (touched == "true" or run_integration):
        return False, ("::error title=Fork changes the CI definitions::This pull request is from a fork and changes "
                       f".github, which defines the workflows that vouch for it, so its own integration run is not "
                       f"accepted as evidence. A maintainer must run the matrix on a trusted branch containing these "
                       f"commits (workflow_dispatch of Hot Core Gate) and merge with bypass.")
    if touched != "true":
        if run_integration and not dispatch:
            return requested_non_hot_core(evidence, head_sha, repo, latest)
        return True, ("No hot-core path is touched by this pull request. The full out-of-process integration "
                      "matrix is not required here.")
    if dispatch:
        if build != "success" or matrix != "success":
            return False, ("::error::This pull request changes the hot core, and the full out-of-process "
                           f"integration matrix did not pass (build: {build}, matrix: {matrix}). See the "
                           "'Detect hot-core changes' summary for the paths that put it here.")
        return True, "This pull request changes the hot core and the full out-of-process integration matrix is green."
    if evidence:
        return True, f"Requested integration {evidence} passed for {head_sha}."
    request = ("Integration runs automatically on each push to a PR labeled `run-integration`; "
               "there is no need to remove and re-add the label." if run_integration else
               "Add the `run-integration` label to start integration.")
    return False, ("::error title=Hot core needs integration::This PR changes the hot core and no passing "
                   f"Requested Integration run exists for {head_sha}. {integration_status(latest, head_sha, repo)} "
                   f"{request} "
                   "This check turns green automatically when that run passes; no new push needed.")


def latest_run(runs, head_sha):
    candidates = [run for run in runs if run["head_sha"] == head_sha and run["event"] == "pull_request"]
    return max(candidates, key=lambda run: run["id"], default=None)


def rerun_target(gate_runs, head_sha, pr_head_sha):
    """The job to re-run. Never refresh a superseded head, a running gate, or a gate that already passed.

    Re-running a job also re-runs the jobs that need it, and nothing else. Re-running all failed jobs would repeat
    the called Requested Integration when a label event cancelled it, although the evidence comes from that event's run.
    """
    if head_sha != pr_head_sha:
        return None
    run = latest_run(gate_runs, head_sha)
    if not run or run["status"] != "completed":
        return None
    failed = {job["name"]: job["id"] for job in run.get("jobs", []) if job["conclusion"] in ("failure", "timed_out")}
    if GATE_JOB not in failed:
        return None
    # The gate cannot pass on a failed detection, and it runs again after detection.
    return failed.get(DETECT_JOB, failed[GATE_JOB])


# GitHub answers 5xx now and then, and a timeout is no verdict either: retry those a bounded number of times,
# then fail closed as before. Client errors (4xx) are never retried.
RETRY_DELAYS = (5, 15)

# One timeout covers every page of a paginated call: listing the ~200 jobs of a requested integration run takes
# about 35 s across 7 pages, so a single-request budget fails every attempt.
REQUEST_TIMEOUT = 30
PAGINATED_TIMEOUT = 180


def transient(error):
    if isinstance(error, subprocess.TimeoutExpired):
        return True
    stderr = error.stderr or ""
    return re.search(r"HTTP 5\d\d", stderr) is not None


def api(path, *, method="GET", paginate=False):
    command = ["gh", "api", "-X", method, path]
    if paginate:
        command += ["--paginate", "--slurp"]
    for delay in (*RETRY_DELAYS, None):
        try:
            result = subprocess.run(command, capture_output=True, text=True, check=True,
                                    timeout=PAGINATED_TIMEOUT if paginate else REQUEST_TIMEOUT)
            return json.loads(result.stdout) if result.stdout.strip() else None
        except (subprocess.CalledProcessError, subprocess.TimeoutExpired) as error:
            if delay is None or not transient(error):
                raise
            time.sleep(delay)


def collection(path, key):
    return [item for page in api(path, paginate=True) for item in page[key]]


def workflow_runs(repo, workflow, head_sha):
    return collection(f"repos/{repo}/actions/workflows/{workflow}/runs"
                      f"?head_sha={head_sha}&event=pull_request&per_page=100", "workflow_runs")


def with_jobs(repo, run):
    # Keep the page small: GitHub 502s on every attempt for runs with ~145 jobs at the default page size.
    return dict(run, jobs=collection(f"repos/{repo}/actions/runs/{run['id']}/jobs?filter=latest&per_page=30",
                                     "jobs"))


def recorded(path):
    return json.loads(Path(path).read_text(encoding="utf-8"))


def evidence_runs(repo, head_sha, runs_json):
    if runs_json:
        return recorded(runs_json)
    standalone = [with_jobs(repo, run) for run in workflow_runs(repo, EVIDENCE_WORKFLOW, head_sha)
                  if run["conclusion"] == "success"]
    # A gate run can be red (for example, specs pending) while its called requested job passed: load every
    # finished one and let the nested job's own conclusion decide. Runs without that job never count.
    same_run = [with_jobs(repo, run) for run in workflow_runs(repo, GATE_WORKFLOW, head_sha)
                if run.get("status") == "completed" and run.get("conclusion") in ("success", "failure")]
    return standalone + same_run


def latest_requested(repo, head_sha, runs_json):
    """The newest run that was not skipped, or the newest skipped one when there is nothing else."""
    runs = recorded(runs_json) if runs_json else workflow_runs(repo, EVIDENCE_WORKFLOW, head_sha)
    # Each label event starts a run, and one for another label is skipped at once. It can have a higher id than
    # the run doing the work.
    not_skipped = [run for run in runs if run.get("conclusion") != "skipped"]
    latest = latest_run(not_skipped, head_sha) or latest_run(runs, head_sha)
    if latest and latest.get("status") == "completed" and not runs_json:
        return with_jobs(repo, latest)
    return latest


def still_requested(repo, head_sha):
    """The payload labels can be stale; honor the request only while the current PR head still carries it."""
    pr = api(f"repos/{repo}/pulls/{os.environ['PR_NUMBER']}")
    return (pr["head"]["sha"] == head_sha
            and any(label["name"] == "run-integration" for label in pr.get("labels", [])))


def same_run_proof_is_complete(state):
    """Check the called workflow's proof and provider coverage before inspecting its jobs."""
    proven = os.environ.get("REQUESTED_PROVEN", "")
    if os.environ.get("REQUESTED") != "success" or proven not in ("true", "skip"):
        return False
    touched = state["touched"] == "true" or os.environ.get("REQUESTED_TOUCHED") == "true"
    # A reused result (skip) was proven by the earlier run; a fresh one must have used every provider when touched.
    return proven == "skip" or not touched or os.environ.get("REQUESTED_ALL_PROVIDERS") == "true"


def same_run_evidence(state):
    """The called Requested Integration's proof from this run, or None unless every part of it is present."""
    run_id = os.environ.get("GITHUB_RUN_ID", "")
    if not run_id or not same_run_proof_is_complete(state):
        return None
    # GitHub can report successful needs outputs while a rerun matrix job is still queued.
    jobs = with_jobs(state["repo"], {"id": run_id})["jobs"]
    aggregates = [job for job in jobs if is_evidence_job(job["name"])]
    state["pending"] = any(in_flight(workflow_jobs(jobs, aggregate)) for aggregate in aggregates)
    if not requested_jobs_passed(jobs):
        return None
    server = os.environ.get("GITHUB_SERVER_URL", "https://github.com")
    return f"{server}/{state['repo']}/actions/runs/{run_id}"


def gate(arguments):
    state = {name: os.environ.get(name.upper(), "") for name in ("detect", "touched", "build", "matrix")}
    # Anything but an explicit "false" counts as a change: a diff that could not be computed must not clear a fork.
    state.update(dispatch=os.environ.get("DISPATCH") == "true", fork=os.environ.get("FORK") == "true",
                 head_sha=os.environ["HEAD_SHA"], repo=os.environ["REPO"], evidence=None, latest=None,
                 run_integration=os.environ.get("RUN_INTEGRATION") == "true",
                 ci_changed=os.environ.get("CI_CHANGED", "") != "false")
    load_integration_evidence(state, arguments.runs_json)
    if state.pop("pending", False):
        return pending("Requested Integration", pending_detail(state))
    integration_ok, integration_message = with_exclusion_summary(decide(**state))
    if state["dispatch"] or state["detect"] != "success":
        return integration_ok, integration_message
    return combine_with_specs(integration_ok, integration_message, state, arguments)


def pending_detail(state):
    if state["latest"]:
        return integration_status(state["latest"], state["head_sha"], state["repo"])
    return f"Requested Integration is still running for {state['head_sha']}."


def combine_with_specs(integration_ok, integration_message, state, arguments):
    latest = latest_build(state["repo"], state["head_sha"], arguments.build_runs_json)
    # Fork builds can sit awaiting approval and are never refreshed, so they report at once with the manual hint.
    if integration_ok and not state["fork"]:
        latest = await_specs(latest, state, arguments.build_runs_json)
    specs_ok, specs_message = specs_verdict(latest, state)
    if integration_ok and specs_ok is None:
        return None, specs_message
    return integration_ok and specs_ok, integration_message + "\n" + specs_message


def requested_in_progress():
    return os.environ.get("REQUESTED", "") not in ("", "success", "failure", "cancelled", "skipped")


def green_evidence_url(state, runs_json):
    runs = evidence_runs(state["repo"], state["head_sha"], runs_json)
    green = next((run for run in runs if has_green_evidence([run], state["head_sha"])), None)
    if green:
        return green.get("html_url") or f"https://github.com/{state['repo']}/actions/runs/{green['id']}"
    return None


def integration_lookup_required(state):
    return state["touched"] == "true" or state["run_integration"]


def can_load_integration(state):
    # A fork that changes the CI definitions is refused whatever the evidence says, so nothing is fetched for it.
    return state["detect"] == "success" and not state["dispatch"] and not (state["fork"] and state["ci_changed"])


def load_integration_evidence(state, runs_json):
    if not can_load_integration(state):
        return
    if requested_in_progress():
        state["pending"] = True
        return
    same_run = same_run_evidence(state)
    if same_run or (state["touched"] != "true" and state["run_integration"]):
        # The payload labels can be stale, so the current PR decides whether this proof is requested.
        state["run_integration"] = still_requested(state["repo"], state["head_sha"])
    if same_run and state["run_integration"]:
        state["evidence"] = same_run
        return
    if not integration_lookup_required(state):
        return
    state["latest"] = latest_requested(state["repo"], state["head_sha"], runs_json)
    if in_flight(state["latest"]):
        state["pending"] = True
        return
    state["evidence"] = green_evidence_url(state, runs_json)


def latest_build(repo, head_sha, runs_json):
    """Only the newest PR build for this exact head can supply specs evidence."""
    runs = recorded(runs_json) if runs_json else workflow_runs(repo, BUILD_WORKFLOW, head_sha)
    latest = latest_run(runs, head_sha)
    if latest and latest["status"] == "completed" and not runs_json:
        return with_jobs(repo, latest)
    return latest


def await_specs(latest, state, runs_json):
    """Keep the required check running until the exact-head build has a final verdict.

    The polling budget leaves time to exit before the job timeout. Completion refresh can
    re-evaluate the gate; integration/detection failures never enter this wait or become pending successes.
    """
    deadline = time.monotonic() + 25 * 60
    while in_flight(latest):
        if time.monotonic() >= deadline:
            return latest
        print(f"Waiting for .NET Build & Integration specs for {state['head_sha']} (run {latest['id']}).", flush=True)
        time.sleep(30)
        latest = latest_build(state["repo"], state["head_sha"], runs_json)
    return latest


def specs_passed(latest):
    return bool(latest and latest["status"] == "completed" and any(
        job["name"] == "specs" and job["conclusion"] == "success" for job in latest.get("jobs", [])))


def specs_detail(latest, state):
    if latest is None:
        return f".NET Build & Integration has not started for {state['head_sha']}."
    url = latest.get("html_url") or f"https://github.com/{state['repo']}/actions/runs/{latest['id']}"
    job = next((job for job in latest.get("jobs", []) if job["name"] == "specs"), None)
    conclusion = job["conclusion"] if job else "missing"
    return f".NET Build & Integration specs conclusion: {conclusion} for {state['head_sha']}: {url}"


def specs_verdict(latest, state):
    if os.environ.get("BUILD_TRIGGERED") != "true" and latest is None:
        return True, ".NET Build & Integration was not triggered; specs are not required."
    if in_flight(latest):
        return pending("Specs", f".NET Build & Integration is still running for {state['head_sha']}.")
    if specs_passed(latest):
        return True, f".NET Build & Integration specs passed for {state['head_sha']}."
    retry = ("Re-run this check after specs pass; fork PRs do not refresh automatically." if state["fork"] else
             "This check turns green automatically when it passes.")
    return False, f"::error title=Specs required::{specs_detail(latest, state)} {retry}"


def current_pr(repo, head_sha, pr_json):
    if pr_json:
        return recorded(pr_json)
    number = os.environ.get("PR_NUMBER")
    if number:
        return api(f"repos/{repo}/pulls/{number}")
    pulls = api(f"repos/{repo}/commits/{head_sha}/pulls")
    return next((pr for pr in pulls if pr["state"] == "open" and pr["head"]["sha"] == head_sha
                 and pr["head"]["repo"]["full_name"] == repo), None)


def gate_runs(repo, head_sha, runs_json):
    if runs_json:
        return recorded(runs_json)
    runs = workflow_runs(repo, GATE_WORKFLOW, head_sha)
    latest = latest_run(runs, head_sha)
    if latest and latest["status"] == "completed":
        return [with_jobs(repo, latest)]
    return runs


def refresh_evidence_error(repo, head_sha, arguments):
    requested = latest_requested(repo, head_sha, arguments.runs_json)
    build = latest_build(repo, head_sha, arguments.build_runs_json)
    if in_flight(requested) or in_flight(build):
        return "Nothing to do: required Requested Integration or build jobs are still running."
    if os.environ.get("SOURCE_WORKFLOW", "").rsplit("/", 1)[-1] == BUILD_WORKFLOW:
        if not build or build["status"] != "completed":
            return "Nothing to do: no completed specs evidence for this head commit."
    elif not has_green_evidence(evidence_runs(repo, head_sha, arguments.runs_json), head_sha):
        return "Nothing to do: no green requested-integration evidence for this head commit."
    return None


def refresh(arguments):
    repo, head_sha = os.environ["REPO"], os.environ["HEAD_SHA"]
    pr = current_pr(repo, head_sha, arguments.pr_json)
    if not pr or pr["head"]["sha"] != head_sha:
        return True, "Nothing to do: the pull request head has moved or no matching pull request exists."
    if error := refresh_evidence_error(repo, head_sha, arguments):
        return True, error
    runs = gate_runs(repo, head_sha, arguments.gate_runs_json)
    latest = latest_run(runs, head_sha)
    if latest and latest["status"] != "completed":
        # A gate run waits for its called integration jobs (tens of minutes); it reports itself when it finishes.
        return True, "Nothing to do: the latest hot-core gate is still running and will report for itself."
    # Re-read: a new push owns the check now if the head moved meanwhile.
    pr = current_pr(repo, head_sha, arguments.pr_json)
    target = rerun_target(runs, head_sha, pr["head"]["sha"] if pr else "")
    if target is None:
        return True, "Nothing to do: the latest gate did not fail or the pull request head moved."
    if arguments.dry_run:
        return True, f"Would re-run Hot Core Gate job {target}."
    api(f"repos/{repo}/actions/jobs/{target}/rerun", method="POST")
    return True, f"Re-running Hot Core Gate job {target}."


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    gate_parser = commands.add_parser("gate")
    gate_parser.add_argument("--runs-json", help="Recorded runs with embedded jobs (no API lookup).")
    gate_parser.add_argument("--build-runs-json", help="Recorded .NET Build & Integration runs with jobs.")
    refresh_parser = commands.add_parser("refresh")
    refresh_parser.add_argument("--runs-json", help="Recorded requested-integration runs with jobs.")
    refresh_parser.add_argument("--gate-runs-json", help="Recorded Hot Core Gate runs with jobs.")
    refresh_parser.add_argument("--pr-json", help="Recorded current pull request, including head.sha.")
    refresh_parser.add_argument("--dry-run", action="store_true")
    refresh_parser.add_argument("--build-runs-json", help="Recorded .NET Build & Integration runs with jobs.")
    detect_parser = commands.add_parser("detect-build")
    detect_parser.add_argument("--base", default="")
    detect_parser.add_argument("--head", default="HEAD")
    arguments = parser.parse_args()
    try:
        ok, message = {"gate": gate, "refresh": refresh, "detect-build": detect_build}[arguments.command](arguments)
    except (subprocess.SubprocessError, OSError, ValueError, KeyError, TypeError) as error:
        detail = getattr(error, "stderr", None) or str(error)
        ok, message = False, f"::error::Hot-core gate API/input error; failing closed: {detail.strip()}"
    print(message)
    if summary := os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(summary, "a", encoding="utf-8") as file:
            file.write(message + "\n")
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
