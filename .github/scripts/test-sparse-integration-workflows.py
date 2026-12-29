# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

"""Guard trigger separation and check names so unrelated labels cannot mask failures."""

from dataclasses import dataclass
from itertools import product
import importlib.util
import json
import os
from pathlib import Path
import re
import shlex
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

import integration_lane_exclusions as exclusions
import yaml

WORKFLOWS = Path(__file__).resolve().parents[1] / "workflows"
EFFECTIVE_LABEL = ("(github.event.action == 'labeled' && github.event.label.name || "
                   "contains(github.event.pull_request.labels.*.name, 'run-integration') && "
                   "'run-integration' || 'none')")


GATE = "already-ran"


def prerequisites_of(job):
    """The job's needs without the already-ran gate, which every job carries."""
    return [name for name in job["needs"] if name != GATE]


def workflow(filename):
    # PyYAML treats `on` as YAML 1.1's boolean true; BaseLoader keeps GitHub's key intact.
    with (WORKFLOWS / filename).open(encoding="utf-8") as file:
        return yaml.load(file, Loader=yaml.BaseLoader)


@dataclass(frozen=True)
class ConditionContext:
    event: str
    requested: bool
    results: dict
    cancelled: bool = False
    actor: str = "contributor"
    gate_skip: str = "false"

    def bindings(self):
        values = {
            "github.event_name": self.event,
            "github.actor": self.actor,
            "inputs.integration_requested": self.requested,
            "cancelled()": self.cancelled,
            "always()": True,
        }
        values.update({f"needs.{name}.result": result for name, result in self.results.items()})
        # The already-ran gate only skips a prior-success schedule run; every context here is a normal run.
        values["needs.already-ran.outputs.skip"] = self.gate_skip
        return values


def implicit_success_allows(expression, dependencies, results):
    statuses = ("success()", "failure()", "cancelled()", "always()")
    if any(status in expression for status in statuses):
        return True
    return all(results[dependency] == "success" for dependency in dependencies)


def evaluate_boolean_condition(expression, bindings):
    for token, value in bindings.items():
        expression = expression.replace(token, repr(value))
    expression = expression.replace("&&", " and ").replace("||", " or ")
    expression = re.sub(r"!(?!=)", " not ", expression).strip()
    # Only substituted literals and boolean/comparison operators may reach eval.
    remainder = re.sub(r"'[^']*'|True|False|and|or|not|==|!=|[()\s]", "", expression)
    if remainder:
        raise AssertionError(f"Unsupported condition tokens: {remainder}")
    return eval(expression, {"__builtins__": {}}, {})


def condition_allows(job, context):
    """Evaluate these jobs' boolean conditions, including GitHub's implicit success().

    This checks eligibility after needs complete, not scheduler timing. Separate DAG
    assertions below prove which jobs must complete before DEVELOPMENT is eligible.
    """
    expression = job["if"].removeprefix("${{").removesuffix("}}").strip()
    results = {GATE: "success", **context.results}
    if not implicit_success_allows(expression, job["needs"], results):
        return False
    return evaluate_boolean_condition(expression, context.bindings())


def dependency_ancestors(jobs, job_id):
    ancestors = set(jobs[job_id].get("needs", []))
    for dependency in jobs[job_id].get("needs", []):
        ancestors.update(dependency_ancestors(jobs, dependency))
    return ancestors


class SparseIntegrationWorkflows(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.build = workflow("dotnet-build.yml")
        cls.hot_core = workflow("hot-core-gate.yml")
        cls.requested = workflow("requested-integration.yml")
        cls.integration = workflow("integration.yml")
        cls.refresh = workflow("hot-core-gate-refresh.yml")

    def test_ordinary_checks_never_run_for_any_label_event(self):
        for ordinary in (self.build, self.hot_core):
            with self.subTest(workflow=ordinary["name"]):
                self.assertEqual(["opened", "synchronize", "reopened"],
                                 ordinary["on"]["pull_request"]["types"])
                self.assertNotIn("push", ordinary["on"])

    def test_build_keeps_the_explicit_path_contract_and_nightly_schedule(self):
        paths = self.build["on"]["pull_request"]["paths"]
        self.assertIn("Source/**", paths)
        self.assertIn("Directory.Packages.props", paths)
        self.assertNotIn("**", paths)
        self.assertEqual("23 2 * * *", self.build["on"]["schedule"][0]["cron"])
        self.assertIn("workflow_dispatch", self.build["on"])
        self.assertIn("workflow_dispatch", self.hot_core["on"])

    def test_requested_workflow_runs_on_labels_pushes_and_reopening_without_path_filter(self):
        # synchronize and reopened reach this workflow through hot-core-gate.yml's same-run call instead.
        self.assertEqual(["labeled"], self.requested["on"]["pull_request"]["types"])
        self.assertNotIn("paths", self.requested["on"]["pull_request"])
        self.assertEqual("requested-integration-${{ github.event.pull_request.number || github.ref }}-"
                         + "${{ " + EFFECTIVE_LABEL + " }}", self.requested["concurrency"]["group"])
        self.assertEqual("true", self.requested["concurrency"]["cancel-in-progress"])

    def test_unrelated_label_skips_distinctly_named_checks(self):
        ordinary_names = set(self.build["jobs"]) | set(self.hot_core["jobs"])
        for job_id, job in self.requested["jobs"].items():
            with self.subTest(job=job_id):
                self.assertNotIn(job_id, ordinary_names)
                self.assertIn(EFFECTIVE_LABEL + " == 'run-integration'", job["if"])
                self.assertEqual(job_id + "-${{ " + EFFECTIVE_LABEL + " }}", job["name"])

    def test_effective_label_preserves_evidence_names_and_job_eligibility(self):
        for (action, label), carries_label, same_repo, cancelled, mode, ci_changed in product(
                (("labeled", "run-integration"), ("labeled", "patch"), ("synchronize", ""), ("reopened", "")),
                (False, True), (False, True), (False, True), ("full", "selected", "skip"), ("true", "false")):
            with self.subTest(action=action, label=label, carries_label=carries_label,
                              same_repo=same_repo, cancelled=cancelled, mode=mode, ci_changed=ci_changed):
                bindings = {"github.event.action": action, "github.event.label.name": label,
                            "contains(github.event.pull_request.labels.*.name, 'run-integration')": carries_label,
                            "github.event.pull_request.head.repo.full_name == github.repository": same_repo,
                            "needs.requested-detect-hot-core.outputs.mode": mode,
                            "needs.requested-detect-hot-core.outputs.ci_changed": ci_changed,
                            "cancelled()": cancelled}
                expected = label if action == "labeled" else "run-integration" if carries_label else "none"
                self.assertEqual(expected, evaluate_boolean_condition(EFFECTIVE_LABEL, bindings))
                for job_id, job in self.requested["jobs"].items():
                    expression = job["if"].removeprefix("${{").removesuffix("}}").strip()
                    # A carried-forward push (selection mode `skip`) keeps the matrix job from running; the gate still reports.
                    # A fork is detected like any other pull request and runs the matrix unless it changes .github.
                    runs_matrix = (same_repo or ci_changed != "true") and mode != "skip"
                    eligible = expected == "run-integration" and (
                        not cancelled if job_id == "hot-core-gate-requested"
                        else runs_matrix if job_id == "requested-integration" else True)
                    self.assertEqual(eligible, evaluate_boolean_condition(expression, bindings))
                    self.assertEqual(job_id + "-" + expected,
                                     job["name"].replace("${{ " + EFFECTIVE_LABEL + " }}", expected))

    def test_every_integration_lane_runs_only_when_discovery_says_it_is_selected(self):
        jobs = self.integration["jobs"]
        for job_id, flag in (("client-integration-specs", "client-run"), ("kernel-integration-specs", "kernel-run"),
                             ("clustering-integration-specs", "clustering-run"), ("sql-clustering-integration-specs", "sql-run")):
            self.assertEqual(f"needs.discover.outputs.{flag} == 'true'", jobs[job_id]["if"], job_id)
        lanes = next(step for step in jobs["discover"]["steps"] if step.get("id") == "lanes")
        # No selection (nightly, manual, hot core) must run every lane, never none.
        self.assertIn('if [ -z "$SELECTION" ]', lanes["run"])
        self.assertIn('echo "client=true"; echo "kernel=true"; echo "clustering=true"; echo "sql=true"', lanes["run"])

    def test_a_selection_narrows_only_requested_pull_request_runs(self):
        integration = self.build["jobs"]["integration"]
        self.assertEqual("${{ github.event_name == 'pull_request' && inputs.integration_selection || '' }}",
                         integration["with"]["selection"])
        requested = self.requested["jobs"]["requested-integration"]
        self.assertEqual("${{ needs.requested-detect-hot-core.outputs.selection }}", requested["with"]["integration_selection"])
        self.assertEqual("", self.build["on"]["workflow_call"]["inputs"]["integration_selection"]["default"])
        self.assertEqual("", self.integration["on"]["workflow_call"]["inputs"]["selection"]["default"])

    def test_selection_is_computed_after_hot_core_detection_and_fails_closed_to_the_whole_matrix(self):
        detect = self.requested["jobs"]["requested-detect-hot-core"]
        steps = [step.get("id") for step in detect["steps"]]
        self.assertLess(steps.index("detect"), steps.index("select"))
        select = next(step for step in detect["steps"] if step.get("id") == "select")
        self.assertIn("test-select-integration.py", select["run"])
        self.assertEqual("${{ steps.detect.outputs.touched }}", select["env"]["TOUCHED"])
        self.assertEqual("read", detect["permissions"]["actions"])
        self.assertEqual("${{ steps.select.outputs.mode }}", detect["outputs"]["mode"])

    def test_the_gate_accepts_a_skipped_matrix_only_when_selection_chose_to_skip(self):
        gate = next(step for step in self.requested["jobs"]["hot-core-gate-requested"]["steps"] if step["name"] == "Decide")
        script = gate["run"]
        self.assertEqual("${{ needs.requested-detect-hot-core.outputs.mode }}", gate["env"]["MODE"])
        self.assertIn('[ "$MODE" = "skip" ] && [ "$INTEGRATION" = "skipped" ]', script)
        # The skip allowance sits after the fork and detection checks, and before the matrix-ran check.
        self.assertLess(script.index('"$FORK" = "true"'), script.index('"$MODE" = "skip"'))
        self.assertLess(script.index('"$DETECT" != "success"'), script.index('"$MODE" = "skip"'))
        self.assertLess(script.index('"$MODE" = "skip"'), script.index('-z "$ALL_PROVIDERS"'))

    def test_hot_core_detection_precedes_one_requested_matrix(self):
        jobs = self.requested["jobs"]
        build = jobs["requested-integration"]
        self.assertEqual(["requested-detect-hot-core"], build["needs"])
        self.assertEqual("./.github/workflows/dotnet-build.yml", build["uses"])
        self.assertEqual("true", build["with"]["integration_requested"])
        self.assertEqual("${{ needs.requested-detect-hot-core.outputs.touched == 'true' }}",
                         build["with"]["all_providers"])
        self.assertFalse(any(job.get("uses") == "./.github/workflows/integration.yml"
                             for job in jobs.values()))
        self.assertEqual(1, sum(job.get("uses") == "./.github/workflows/integration.yml"
                                for job in self.build["jobs"].values()))
        self.assertEqual({"requested-integration", "requested-detect-hot-core"},
                         set(jobs["hot-core-gate-requested"]["needs"]))
        for job in ("dotnet-build-development-requested", "integration", "integration-api", "mongodb", "neo4j"):
            self.assertIn("inputs.integration_requested", self.build["jobs"][job]["if"])
        for name in ("Build development Docker image", "Save development Docker image", "Upload development Docker image"):
            step = next(step for step in self.build["jobs"]["dotnet-build"]["steps"] if step.get("name") == name)
            self.assertIn("inputs.integration_requested", step["if"])

    def test_hot_core_gate_receives_the_selected_provider_set(self):
        self.assertIn("all_providers", self.build["on"]["workflow_call"]["inputs"])
        self.assertEqual("${{ github.event_name != 'pull_request' || inputs.all_providers }}",
                         self.build["jobs"]["integration"]["with"]["all-providers"])
        self.assertEqual("${{ jobs.integration.outputs.all-providers }}",
                         self.build["on"]["workflow_call"]["outputs"]["all_providers"]["value"])
        self.assertEqual("${{ jobs.discover.outputs.all-providers }}",
                         self.integration["on"]["workflow_call"]["outputs"]["all-providers"]["value"])
        gate = self.requested["jobs"]["hot-core-gate-requested"]["steps"][0]
        self.assertEqual("${{ needs.requested-integration.outputs.all_providers }}",
                         gate["env"]["ALL_PROVIDERS"])
        self.assertIn('if [ "$ALL_PROVIDERS" != "true" ]', gate["run"])

    def test_called_workflow_pushes_nothing_and_forwards_secrets_to_shards(self):
        build = self.requested["jobs"]["requested-integration"]
        self.assertEqual("read", build["permissions"]["packages"])
        self.assertEqual("read", self.build["jobs"]["dotnet-build"]["permissions"]["packages"])
        self.assertEqual("inherit", build["secrets"])
        self.assertEqual("inherit", self.build["jobs"]["integration"]["secrets"])
        self.assertEqual("read", self.build["jobs"]["integration"]["permissions"]["packages"])
        self.assertIn("github.event.pull_request.number", self.requested["concurrency"]["group"])
        self.assertEqual("${{ github.workflow }}-${{ github.ref }}", self.build["concurrency"]["group"])

    def test_ordinary_pr_checks_the_dockerfile_without_pushing(self):
        steps = self.build["jobs"]["package-verification"]["steps"]
        smoke = next(step for step in steps if step.get("name") == "Verify local Docker image without push")
        self.assertEqual("github.event_name == 'pull_request' && !inputs.integration_requested", smoke["if"])
        self.assertIn("Source/Kernel/Server/bin/Release/net11.0/.", smoke["run"])
        self.assertIn("docker build", smoke["run"])
        self.assertIn("Docker/Local/Dockerfile", smoke["run"])
        self.assertNotIn("docker push", smoke["run"])
        self.assertGreater(steps.index(smoke), next(index for index, step in enumerate(steps)
                                                   if step.get("name") == "Extract Release build output"))

    def test_fork_request_runs_unless_it_changes_the_ci_definitions(self):
        jobs = self.requested["jobs"]
        # Detection runs for every pull request. The matrix runs for a fork unless the fork changes .github.
        self.assertNotIn("head.repo.full_name", jobs["requested-detect-hot-core"]["if"])
        self.assertIn("github.event.pull_request.head.repo.full_name == github.repository || "
                      "needs.requested-detect-hot-core.outputs.ci_changed != 'true'", jobs["requested-integration"]["if"])
        self.assertEqual("${{ steps.ci.outputs.changed }}", jobs["requested-detect-hot-core"]["outputs"]["ci_changed"])
        ci = next(step for step in jobs["requested-detect-hot-core"]["steps"]
                  if step.get("name") == "Detect changes to the CI definitions")
        self.assertIn('git diff --quiet "$BASE_SHA" "$HEAD_SHA" -- .github', ci["run"])
        gate = jobs["hot-core-gate-requested"]["steps"][0]
        self.assertEqual("${{ github.event.pull_request.head.repo.full_name != github.repository }}",
                         gate["env"]["FORK"])
        self.assertEqual("${{ needs.requested-detect-hot-core.outputs.ci_changed }}", gate["env"]["CI_CHANGED"])
        # Anything but an explicit "false" keeps a fork out, and the check comes before the evidence is read.
        self.assertLess(gate["run"].index('if [ "$FORK" = "true" ] && [ "$CI_CHANGED" != "false" ]'),
                        gate["run"].index('if [ "$DETECT" != "success" ]'))
        self.assertIn("::notice title=Integration not accepted for this fork PR", gate["run"])
        self.assertNotIn("pull_request_target", self.requested["on"])

    def test_the_gate_runs_a_fork_but_keeps_one_that_changes_the_ci_definitions_out(self):
        gate_jobs = self.hot_core["jobs"]
        self.assertNotIn("head.repo.full_name", gate_jobs["requested"]["if"])
        self.assertEqual("${{ steps.ci.outputs.changed }}", gate_jobs["detect"]["outputs"]["ci-changed"])
        decide = next(step for step in gate_jobs["hot-core-gate"]["steps"] if step.get("name") == "Decide")
        self.assertEqual("${{ needs.detect.outputs.ci-changed }}", decide["env"]["CI_CHANGED"])

    def test_the_image_travels_as_an_artifact_so_a_read_only_token_runs_the_matrix(self):
        # A pull request from a fork has a read-only token: nothing on the path it takes may push or log in to the
        # registry, and every shard that starts the kernel image loads it from the run instead of pulling it.
        for name in ("dotnet-build.yml", "hot-core-gate.yml", "integration.yml", "requested-integration.yml"):
            text = (WORKFLOWS / name).read_text(encoding="utf-8")
            with self.subTest(workflow=name):
                self.assertNotIn("packages: write", text)
                self.assertNotIn("docker push", text)
        self.assertEqual("${{ needs.dotnet-build.outputs.chronicle-image-artifact }}",
                         self.build["jobs"]["integration"]["with"]["chronicle-image-artifact"])
        self.assertEqual("${{ needs.build.outputs.chronicle-image-artifact }}",
                         self.hot_core["jobs"]["full-out-of-process-matrix"]["with"]["chronicle-image-artifact"])
        for job in ("client-integration-specs", "sql-clustering-integration-specs"):
            steps = self.integration["jobs"][job]["steps"]
            download = next(step for step in steps if step.get("name") == "Download Chronicle image")
            load = next(step for step in steps if step.get("name") == "Load Chronicle image")
            with self.subTest(job=job):
                self.assertEqual("${{ inputs.chronicle-image-artifact }}", download["with"]["name"])
                self.assertIn("docker load", load["run"])
                self.assertLess(steps.index(download), steps.index(load))

    def test_hot_core_summary_spec_runs_in_ci(self):
        step = next(step for step in self.hot_core["jobs"]["detect"]["steps"]
                    if step.get("name") == "Assert the hot-core contract is intact")
        for suite in ("test-detect-hot-core-changes.py", "test-evaluate-hot-core-gate.py", "test-evaluate-hot-core-gate-jobs.py"):
            self.assertIn(f'trusted_python "$GATE_TOOLS"/.github/scripts/{suite}', step["run"])
        self.assertNotIn("if [ -f", step["run"])

    def test_gate_tools_use_the_base_revision_with_no_persisted_credentials(self):
        revision = "${{ github.event.pull_request.base.sha }}"
        for job_id in ("detect", "hot-core-gate"):
            steps = self.hot_core["jobs"][job_id]["steps"]
            checkouts = [step["with"] for step in steps
                         if step.get("uses", "").startswith("actions/checkout@")]
            tools = next(step for step in steps if step.get("name") == "Materialise gate tools")
            with self.subTest(job=job_id):
                self.assertEqual(revision, tools["env"]["BASE_SHA"])
                self.assertIn('tools="$RUNNER_TEMP/gate-tools"', tools["run"])
                self.assertIn('archive "$revision" .github | tar -x -C "$tools"', tools["run"])
                self.assertTrue(all(checkout["persist-credentials"] == "false" for checkout in checkouts))
                commands = "\n".join(step.get("run", "") for step in steps)
                self.assertNotIn("python3 .github/scripts/", commands)
                self.assertIn('"$GATE_TOOLS"/.github/scripts/evaluate-hot-core-gate.py', commands)
                for command in commands.splitlines():
                    if "python3 " in command:
                        self.assertTrue(command.strip().startswith("python3 -I "))
        data = self.hot_core["jobs"]["detect"]["steps"][0]["with"]
        self.assertEqual("0", data["fetch-depth"])
        self.assertNotIn("ref", data)
        self.assertNotIn("path", data)

    def test_detection_policy_requires_trusted_tools_with_the_policy_option(self):
        detect = self.hot_core["jobs"]["detect"]
        self.assertEqual({"contents": "read"}, detect["permissions"])
        tools = next(step for step in detect["steps"] if step.get("name") == "Materialise gate tools")
        self.assertIn('show "$revision:.github/scripts/detect-hot-core-changes.py"', tools["run"])
        self.assertIn("grep -F -- '--policy-root'", tools["run"])
        self.assertIn('"refs/heads/$DEFAULT_BRANCH"', tools["run"])
        steps = detect["steps"]
        for name in ("Assert the hot-core contract is intact", "Detect hot-core changes"):
            step = next(step for step in steps if step.get("name") == name)
            with self.subTest(step=name):
                self.assertIn('detect-hot-core-changes.py --policy-root "$GATE_TOOLS"', step["run"])
                self.assertNotIn("grep", step["run"])
                self.assertNotIn("policy_args", step["run"])

    def test_build_tests_the_pull_requests_own_gate_scripts(self):
        step = next(step for step in self.build["jobs"]["dotnet-build"]["steps"]
                    if step.get("name") == "Spec prerelease artifact handoff without caches")
        self.assertIn("python3 .github/scripts/test-detect-hot-core-changes.py", step["run"])
        self.assertIn("python3 .github/scripts/test-evaluate-hot-core-gate.py", step["run"])
        self.assertIn("python3 .github/scripts/test-evaluate-hot-core-gate-jobs.py", step["run"])

    def test_gate_imports_ignore_the_data_directory_and_python_environment(self):
        script = Path(__file__).with_name("evaluate-hot-core-gate.py").resolve()
        with tempfile.TemporaryDirectory() as directory:
            for module in ("json", "integration_lane_exclusions", "sitecustomize"):
                Path(directory, f"{module}.py").write_text("raise RuntimeError('data module imported')\n")
            env = {**os.environ, "PYTHONPATH": directory, "PYTHONUSERBASE": directory}
            result = subprocess.run([sys.executable, "-E", "-s", str(script), "--help"],
                                    cwd=directory, env=env, capture_output=True, text=True, timeout=10)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("", result.stderr)
        self.assertIn("detect-build", result.stdout)

    def test_refresh_is_default_branch_only_and_least_privilege(self):
        self.assertEqual({"workflow_run": {"workflows": [self.requested["name"], self.build["name"]],
                                               "types": ["completed"]}},
                         self.refresh["on"])
        self.assertEqual("Requested Integration", self.requested["name"])
        self.assertEqual({}, self.refresh["permissions"])
        job = self.refresh["jobs"]["refresh"]
        self.assertEqual({"contents": "read", "actions": "write", "pull-requests": "read"}, job["permissions"])
        for guard in ("github.event.workflow_run.event == 'pull_request'",
                      "(github.event.workflow_run.conclusion == 'success' || "
                      "github.event.workflow_run.conclusion == 'cancelled' || "
                      "github.event.workflow_run.path == '.github/workflows/dotnet-build.yml')",
                      "github.event.workflow_run.head_repository.full_name == github.repository"):
            self.assertIn(guard, job["if"])
        for step in job["steps"]:
            self.assertFalse(step.get("uses", "").startswith("actions/checkout@"))
            self.assertNotIn("${{", step.get("run", ""))
        tools = job["steps"][0]
        self.assertEqual("${{ github.event.pull_request.base.sha }}", tools["env"]["BASE_SHA"])
        self.assertIn('tools="$RUNNER_TEMP/gate-tools"', tools["run"])
        self.assertNotIn("pull_request_target", self.refresh["on"])
        refresh_step = job["steps"][-1]
        self.assertEqual("${{ github.event.workflow_run.head_sha }}", refresh_step["env"]["HEAD_SHA"])
        self.assertEqual("${{ github.event.workflow_run.path }}", refresh_step["env"]["SOURCE_WORKFLOW"])
        self.assertIn('"$GATE_TOOLS"/.github/scripts/evaluate-hot-core-gate.py refresh', refresh_step["run"])
        self.assertTrue(refresh_step["run"].startswith("python3 -I "))
        self.assertEqual("false", self.refresh["concurrency"]["cancel-in-progress"])
        # workflow_run.event stays pull_request for labeled, synchronize and reopened alike.
        self.assertEqual("github.event.workflow_run.event == 'pull_request' && "
                         "github.event.workflow_run.status == 'completed' && "
                         "(github.event.workflow_run.conclusion == 'success' || "
                         "github.event.workflow_run.conclusion == 'cancelled' || "
                         "github.event.workflow_run.path == '.github/workflows/dotnet-build.yml') && "
                         "github.event.workflow_run.head_repository.full_name == github.repository", job["if"])
        build_path = ".github/workflows/dotnet-build.yml"
        requested_path = ".github/workflows/requested-integration.yml"
        # A cancelled Requested Integration may have held back a refresh; a failed one never refreshes.
        # A build refreshes on any conclusion (refresh checks its specs).
        for event, conclusion, path, same_repo, expected in (
                ("pull_request", "success", requested_path, True, True),
                ("pull_request", "cancelled", requested_path, True, True),
                ("pull_request", "skipped", requested_path, True, False),
                ("pull_request", "failure", requested_path, True, False),
                ("pull_request", "failure", build_path, True, True),
                ("pull_request", "success", build_path, False, False),
                ("schedule", "success", build_path, True, False)):
            with self.subTest(event=event, conclusion=conclusion, path=path, same_repo=same_repo):
                self.assertEqual(expected, evaluate_boolean_condition(job["if"], {
                    "github.event.workflow_run.event": event,
                    "github.event.workflow_run.status": "completed",
                    "github.event.workflow_run.conclusion": conclusion,
                    "github.event.workflow_run.path": path,
                    "github.event.workflow_run.head_repository.full_name == github.repository": same_repo,
                }))

    def test_requested_workflow_is_callable_and_reports_what_the_gate_needs(self):
        outputs = self.requested["on"]["workflow_call"]["outputs"]
        self.assertEqual({"touched", "all_providers", "proven"}, set(outputs))
        self.assertEqual("${{ jobs.requested-detect-hot-core.outputs.touched }}", outputs["touched"]["value"])
        self.assertEqual("${{ jobs.requested-integration.outputs.all_providers }}", outputs["all_providers"]["value"])
        self.assertEqual("${{ jobs.hot-core-gate-requested.outputs.proven }}", outputs["proven"]["value"])
        verdict = self.requested["jobs"]["hot-core-gate-requested"]
        self.assertEqual("${{ steps.decide.outputs.proven }}", verdict["outputs"]["proven"])
        script = next(step for step in verdict["steps"] if step.get("id") == "decide")["run"]
        # proven is written only on the three paths that exit 0 after the checks, never before the fork/detect/matrix checks.
        self.assertEqual(3, script.count('echo "proven='))
        self.assertLess(script.index('"$FORK" = "true"'), script.index('echo "proven=skip"'))
        self.assertLess(script.index('"$DETECT" != "success"'), script.index('echo "proven=skip"'))
        self.assertLess(script.index('"$INTEGRATION" != "success"'), script.index('echo "proven=true"'))
        self.assertLess(script.index('"$ALL_PROVIDERS" != "true"'), script.rindex('echo "proven=true"'))
        self.assertLess(script.index('-z "$ALL_PROVIDERS"'), script.index('echo "proven=true"'))

    def test_the_gate_run_calls_requested_integration_and_waits_for_it(self):
        called = self.hot_core["jobs"]["requested"]
        own = self.requested["jobs"]["requested-integration"]
        self.assertEqual("./.github/workflows/requested-integration.yml", called["uses"])
        self.assertEqual("inherit", called["secrets"])
        self.assertEqual(own["permissions"], called["permissions"])
        self.assertEqual({"contents": "read", "packages": "read", "issues": "read", "actions": "read"},
                         called["permissions"])
        for guard in ("github.event_name == 'pull_request'",
                      "contains(github.event.pull_request.labels.*.name, 'run-integration')"):
            self.assertIn(guard, called["if"])
        # A pull request from a fork is called like any other: the image is an artifact, so no write is needed.
        self.assertNotIn("head.repo.full_name", called["if"])
        self.assertIn("requested", self.hot_core["jobs"]["hot-core-gate"]["needs"])
        step = next(step for step in self.hot_core["jobs"]["hot-core-gate"]["steps"] if step.get("name") == "Decide")
        for name, value in (("REQUESTED", "result"), ("REQUESTED_PROVEN", "outputs.proven"),
                            ("REQUESTED_TOUCHED", "outputs.touched"),
                            ("REQUESTED_ALL_PROVIDERS", "outputs.all_providers")):
            self.assertEqual("${{ needs.requested." + value + " }}", step["env"][name])

    def test_each_pull_request_event_starts_requested_integration_exactly_once(self):
        called = self.hot_core["jobs"]["requested"]["if"]
        standalone = self.requested["jobs"]["requested-detect-hot-core"]["if"]
        # Each case lists every event GitHub sends for it: opening with labels also sends one labeled event per label.
        for case, events, starts in (
                ("opened with the label", ("opened", "labeled"), ["labeled"]),
                ("label added later", ("labeled",), ["labeled"]),
                ("push", ("synchronize",), ["synchronize"]),
                ("reopened", ("reopened",), ["reopened"])):
            with self.subTest(case=case):
                started = []
                for action in events:
                    bindings = {"github.event_name": "pull_request", "github.event.action": action,
                                "github.event.label.name": "run-integration" if action == "labeled" else "",
                                "contains(github.event.pull_request.labels.*.name, 'run-integration')": True,
                                "github.event.pull_request.head.repo.full_name == github.repository": True}
                    if action in self.requested["on"]["pull_request"]["types"]:
                        started += [action] * evaluate_boolean_condition(standalone, bindings)
                    if action in self.hot_core["on"]["pull_request"]["types"]:
                        started += [action] * evaluate_boolean_condition(called, bindings)
                self.assertEqual(starts, started)

    def test_gate_check_identity_and_event_contract_are_unchanged(self):
        job = self.hot_core["jobs"]["hot-core-gate"]
        self.assertEqual("hot-core-gate", job.get("name", "hot-core-gate"))
        self.assertIsNone(job.get("uses"))
        self.assertEqual("always()", job["if"])
        self.assertEqual(["opened", "synchronize", "reopened"], self.hot_core["on"]["pull_request"]["types"])
        self.assertNotIn("labeled", self.hot_core["on"]["pull_request"]["types"])
        # Caller, called workflow and the build's own group never share a key (or one would cancel the other).
        # Everything called from hot-core-gate.yml inherits its github.workflow, so resolve the groups as that run sees them.
        def resolve(group):
            for token, value in (("${{ " + EFFECTIVE_LABEL + " }}", "run-integration"),
                                 ("${{ github.event.pull_request.number || github.ref }}", "7"),
                                 ("${{ github.workflow }}", "Hot Core Gate"), ("${{ github.ref }}", "refs/pull/7/merge"),
                                 ("${{ github.event.pull_request.number }}", "7")):
                group = group.replace(token, value)
            self.assertNotIn("${{", group)
            return group
        groups = [resolve(workflow["concurrency"]["group"])
                  for workflow in (self.hot_core, self.requested, self.build)]
        self.assertEqual(len(groups), len(set(groups)), groups)
        # Pushes still supersede the whole chain.
        self.assertEqual("true", self.hot_core["concurrency"]["cancel-in-progress"])

    def test_every_entry_point_to_requested_integration_shares_one_cancellation_key(self):
        group = self.requested["concurrency"]["group"]
        # The key must not depend on the caller's github.workflow, or the label entry and the gate-run call differ.
        self.assertNotIn("github.workflow", group)

        def resolve(workflow_name, action, label_on_pr):
            bindings = {"github.event.action": action, "github.event.label.name": "run-integration",
                        "contains(github.event.pull_request.labels.*.name, 'run-integration')": label_on_pr}
            effective = evaluate_string_label(bindings)
            return (group.replace("${{ " + EFFECTIVE_LABEL + " }}", effective)
                    .replace("${{ github.event.pull_request.number || github.ref }}", "7"))

        def evaluate_string_label(bindings):
            return "run-integration" if bindings["github.event.action"] == "labeled" or \
                bindings["contains(github.event.pull_request.labels.*.name, 'run-integration')"] else "none"
        # label on H1 (standalone, workflow "Requested Integration"), then push H2 (called from "Hot Core Gate"):
        label_entry = resolve("Requested Integration", "labeled", True)
        push_entry = resolve("Hot Core Gate", "synchronize", True)
        self.assertEqual(label_entry, push_entry)
        # push H2, then relabel: the standalone labeled run supersedes the called one with the same key.
        self.assertEqual(push_entry, resolve("Requested Integration", "labeled", True))
        self.assertEqual("true", self.requested["concurrency"]["cancel-in-progress"])
        # An unrelated label carries no run-integration and never shares the key.
        self.assertNotEqual(push_entry, resolve("Hot Core Gate", "synchronize", False))
        # It stays distinct from the gate caller's key and from dotnet-build's inherited key in both entry points.
        for caller in ("Requested Integration", "Hot Core Gate"):
            others = {self.hot_core["concurrency"]["group"].replace("${{ github.workflow }}", caller)
                      .replace("${{ github.event.pull_request.number || github.ref }}", "7"),
                      self.build["concurrency"]["group"].replace("${{ github.workflow }}", caller)
                      .replace("${{ github.ref }}", "refs/pull/7/merge")}
            self.assertNotIn(push_entry, others)

    def test_hot_core_gate_reports_on_every_pull_request(self):
        trigger = self.hot_core["on"]["pull_request"]
        self.assertNotIn("paths", trigger)
        self.assertNotIn("paths-ignore", trigger)
        self.assertEqual(["**"], trigger["branches"])
        self.assertNotIn("branches-ignore", trigger)
        job = self.hot_core["jobs"]["hot-core-gate"]
        self.assertEqual("always()", job["if"])
        self.assertEqual("hot-core-gate", job.get("name", "hot-core-gate"))

    def test_gate_keeps_check_name_and_evaluates_the_pr_head(self):
        job = self.hot_core["jobs"]["hot-core-gate"]
        self.assertEqual("hot-core-gate", job.get("name", "hot-core-gate"))
        self.assertEqual({"contents": "read", "actions": "read"}, job["permissions"])
        step = next(step for step in job["steps"] if step.get("name") == "Decide")
        self.assertEqual("${{ github.event.pull_request.head.sha || github.sha }}", step["env"]["HEAD_SHA"])
        self.assertEqual("${{ needs.detect.outputs.build-triggered }}", step["env"]["BUILD_TRIGGERED"])
        self.assertEqual("${{ steps.detect.outputs.build-triggered }}",
                         self.hot_core["jobs"]["detect"]["outputs"]["build-triggered"])
        build_detect = next(step for step in self.hot_core["jobs"]["detect"]["steps"] if step.get("id") == "detect")
        self.assertEqual("${{ github.event.pull_request.head.sha || github.sha }}", build_detect["env"]["HEAD_SHA"])
        self.assertIn('evaluate-hot-core-gate.py detect-build --base "$BASE_SHA" --head "$HEAD_SHA"',
                      build_detect["run"])
        self.assertEqual("${{ contains(github.event.pull_request.labels.*.name, 'run-integration') }}",
                         step["env"]["RUN_INTEGRATION"])
        # All three pull_request actions build/detect the merge commit; evidence is keyed to the PR head.
        detect = next(step for step in self.requested["jobs"]["requested-detect-hot-core"]["steps"]
                      if step.get("id") == "detect")
        self.assertEqual("${{ github.sha }}", detect["env"]["HEAD_SHA"])
        self.assertIn('"$GATE_TOOLS"/.github/scripts/evaluate-hot-core-gate.py gate', step["run"])
        self.assertTrue(step["run"].startswith("python3 -I "))
        self.assertEqual("always()", job["if"])

    def test_requested_run_names_the_head_and_skipped_matrix_fails(self):
        self.assertIn("github.event.pull_request.head.sha", self.requested["run-name"])
        gate = self.requested["jobs"]["hot-core-gate-requested"]["steps"][0]
        self.assertEqual("${{ github.event.pull_request.head.sha }}", gate["env"]["HEAD_SHA"])
        run = gate["run"]
        self.assertIn('if [ -z "$ALL_PROVIDERS" ]', run)
        self.assertLess(run.index('-z "$ALL_PROVIDERS"'), run.index('if [ "$TOUCHED" != "true" ]'))

    def test_gate_reads_the_current_pull_request_number(self):
        step = next(step for step in self.hot_core["jobs"]["hot-core-gate"]["steps"] if step.get("name") == "Decide")
        self.assertEqual("${{ github.event.pull_request.number }}", step["env"]["PR_NUMBER"])

    def test_evidence_job_name_matches_the_requested_workflow(self):
        spec = importlib.util.spec_from_file_location("evaluate_hot_core_gate",
                                                      WORKFLOWS.parent / "scripts/evaluate-hot-core-gate.py")
        evaluator = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(evaluator)
        name = self.requested["jobs"]["hot-core-gate-requested"]["name"]
        self.assertEqual(evaluator.EVIDENCE_JOB, name.replace("${{ " + EFFECTIVE_LABEL + " }}", "run-integration"))
        self.assertEqual("hot-core-gate", evaluator.GATE_JOB)

    def test_requested_integration_starts_after_builds_and_preflight_beside_specs(self):
        jobs = self.build["jobs"]
        for job_id in ("integration", "integration-api", "mongodb", "neo4j"):
            with self.subTest(job=job_id):
                job = jobs[job_id]
                self.assertNotIn("specs", job["needs"])
                self.assertIn("integration-preflight", job["needs"])
                self.assertIn("(github.event_name != 'pull_request' || needs.integration-preflight.result == 'success')",
                              job["if"])
                self.assertNotIn("needs.specs", job["if"])
                self.assertIn("!cancelled()", job["if"])
                self.assertIn("needs.dotnet-build.result == 'success'", job["if"])
                self.assertIn("(github.event_name != 'pull_request' || inputs.integration_requested)", job["if"])
        self.assertIn("needs.dotnet-build-development.result == 'success'", jobs["integration"]["if"])
        self.assertIn("github.actor != 'dependabot[bot]'", jobs["integration"]["if"])

    def test_preflight_requires_only_the_cheap_deterministic_checks(self):
        jobs = self.build["jobs"]
        preflight = jobs["integration-preflight"]
        checks = {"wire-compatibility", "grain-compatibility", "spec-runner-checks", "analyzers",
                  "preflight-client-snippets", "preflight-timing-ratchet"}
        self.assertEqual(checks | {GATE}, set(preflight["needs"]))
        self.assertIn("always()", preflight["if"])
        step = preflight["steps"][0]
        self.assertEqual({"${{ needs." + check + ".result }}" for check in checks}, set(step["env"].values()))
        for failed in checks:
            results = dict.fromkeys(preflight["needs"], "success")
            results[failed] = "failure"
            self.assertTrue(condition_allows(preflight, ConditionContext("pull_request", True, results)))
            env = {name: results[value.split(".")[1]] for name, value in step["env"].items()}
            self.assertNotEqual(0, subprocess.run(["bash", "-c", step["run"]], env=env).returncode)
        self.assertEqual(0, subprocess.run(["bash", "-c", step["run"]],
                                          env=dict.fromkeys(step["env"], "success")).returncode)
        for event, requested in (("schedule", True), ("workflow_dispatch", True), ("pull_request", False)):
            results = dict.fromkeys(preflight["needs"], "skipped")
            self.assertFalse(condition_allows(preflight, ConditionContext(event, requested, results)))
        self.assertNotIn("integration-preflight", jobs["specs"]["needs"])
        for name, job in jobs.items():
            if name.startswith("coverage-"):
                self.assertNotIn("integration-preflight", job.get("needs", []))

    def test_preflight_commands_match_the_standalone_checks(self):
        jobs = self.build["jobs"]
        for inline, filename, standalone in (
                ("preflight-client-snippets", "client-snippets.yml", "verify"),
                ("preflight-timing-ratchet", "timing-coupling-ratchet.yml", "timing-coupling-ratchet")):
            job = jobs[inline]
            commands = lambda steps: [step["run"].replace('"$GITHUB_TOKEN"', "${{ secrets.GITHUB_TOKEN }}")
                                      for step in steps if "run" in step]
            self.assertEqual(commands(workflow(filename)["jobs"][standalone]["steps"]), commands(job["steps"]))
            self.assertEqual("ubuntu-latest", job["runs-on"])
            self.assertIn("github.event_name == 'pull_request'", job["if"])
            self.assertIn("inputs.integration_requested", job["if"])
            self.assertNotIn("draft", job["if"])
        registry = next(step for step in jobs["preflight-client-snippets"]["steps"]
                        if step["name"] == "Add GitHub Package Registry to NuGet")
        self.assertEqual({"GITHUB_TOKEN": "${{ secrets.GITHUB_TOKEN }}"}, registry["env"])
        self.assertNotIn("${{ secrets.GITHUB_TOKEN }}", registry["run"])
        runner_commands = [step.get("run") for step in jobs["spec-runner-checks"]["steps"]]
        self.assertIn("python3 .github/scripts/test-generate-integration-matrix.py", runner_commands)

    def test_preflight_blocks_only_requested_pr_lanes_not_nightly_or_dispatch(self):
        jobs = self.build["jobs"]
        for lane, event, result in product(("integration", "integration-api", "mongodb", "neo4j"),
                                           ("pull_request", "schedule", "workflow_dispatch"),
                                           ("success", "failure", "cancelled", "skipped")):
            job = jobs[lane]
            results = dict.fromkeys(job["needs"], "success")
            results["integration-preflight"] = result
            with self.subTest(lane=lane, event=event, preflight=result):
                self.assertEqual(event != "pull_request" or result == "success",
                                 condition_allows(job, ConditionContext(event, True, results)))

    def test_sql_specs_run_in_parallel_without_reducing_coverage(self):
        jobs = self.build["jobs"]
        sql = jobs["specs-sql"]
        self.assertEqual(["postgresql", "sqlserver-1", "sqlserver-2", "sqlserver-3", "sqlserver-4", "remaining"],
                         sql["strategy"]["matrix"]["shard"])
        self.assertEqual("false", sql["strategy"]["fail-fast"])
        steps = sql["steps"]
        run = next(step["run"] for step in steps if step["name"] == "Run SQL specs with coverage")
        self.assertIn("set -euo pipefail", run)
        self.assertIn("sql-spec-filter.py '${{ matrix.shard }}'", run)
        self.assertIn('run-spec-project.mjs --project Source/Kernel/Storage.Sql.Specs/Storage.Sql.Specs.csproj', run)
        self.assertIn('--coverage', run)
        self.assertIn('--filter "$filter"', run)
        self.assertTrue(any(step.get("uses") == "./.github/actions/assert-tests-ran" for step in steps))
        self.assertEqual("coverage-results-specs-sql-${{ matrix.shard }}", steps[-1]["with"]["name"])
        self.assertIn('--coverage', run)
        download = next(step for step in jobs["coverage-merge-and-cache"]["steps"]
                        if step["name"] == "Download the merged coverage of every group")
        self.assertEqual("coverage-partial-*", download["with"]["pattern"])

    def test_ordinary_shards_keep_runtime_guards_and_unique_artifacts(self):
        jobs = self.build["jobs"]
        ordinary = next(step["run"] for step in jobs["specs-other"]["steps"]
                        if step["name"] == "Run tests with coverage")
        # The resource sampler wraps the runner; the runner command itself stays the last line, unchanged.
        self.assertTrue(ordinary.rstrip().endswith(
            "node .github/scripts/run-mixed-specs.mjs --shard ${{ matrix.shard }} --shards 4"))
        self.assertIn("set -euo pipefail", ordinary)
        other = jobs["specs-other"]
        self.assertEqual(["1", "2", "3", "4"], other["strategy"]["matrix"]["shard"])
        self.assertEqual("false", other["strategy"]["fail-fast"])
        self.assertNotIn("continue-on-error", other)
        self.assertEqual("specs-other (${{ matrix.shard }})", other["name"])
        self.assertEqual("coverage-results-specs-other-${{ matrix.shard }}", other["steps"][-1]["with"]["name"])
        self.assertEqual("true", other["steps"][-1]["with"]["overwrite"])
        self.assertTrue(any(step.get("uses") == "./.github/actions/assert-tests-ran" for step in other["steps"]))
        names = [step.get("name") for step in other["steps"]]
        for name in ("Restore mixed runner evaluation inputs", "Restore pinned coverage tool"):
            self.assertLess(names.index(name), names.index("Run tests with coverage"))
        contracts = next(step["run"] for step in jobs["dotnet-build"]["steps"]
                         if step.get("name") == "Spec executable runner contracts and forbid test-host dispatch")
        self.assertIn("test-spec-shards.mjs", contracts)
        self.assertIn("spec-shards.mjs --dry-run", contracts)
        selection = subprocess.run(
            ["node", "--input-type=module", "-e", """
                import { validateSourceProjects } from './.github/scripts/mixed-specs-selection.mjs';
                const source = await validateSourceProjects(process.cwd());
                console.log(JSON.stringify(source.ordinary));
            """], cwd=WORKFLOWS.parents[1], check=True, capture_output=True, text=True, timeout=30)
        projects = json.loads(selection.stdout)
        self.assertNotIn("Source/Kernel/Storage.Sql.Specs/Storage.Sql.Specs.csproj", projects)
        self.assertEqual(28, len(set(projects)))
        self.assertIn("Source/Kernel/Storage.Neo4j.Specs/Storage.Neo4j.Specs.csproj", projects)
        self.assertIn("Source/Clients/XUnit.Integration.v3.Specs/XUnit.Integration.v3.Specs.csproj", projects)
        self.assertIn("Benchmarks/Chronicle.Benchmarks.Clustering.Specs/Chronicle.Benchmarks.Clustering.Specs.csproj", projects)
        self.assertIn("Source/Kernel/Storage.AzureKeyVault.Specs/Storage.AzureKeyVault.Specs.csproj", projects)
        self.assertIn("Source/Kernel/Storage.Vault.Specs/Storage.Vault.Specs.csproj", projects)
        self.assertEqual("ubuntu-latest", jobs["specs-other"]["runs-on"])
        prepare = next(step["run"] for step in jobs["specs-other"]["steps"]
                       if step["name"] == "Build Azure Key Vault specs when absent from solution")
        self.assertIn('if [ "$listed" = false ]; then', prepare)
        self.assertIn("dotnet build Source/Kernel/Storage.AzureKeyVault.Specs/Storage.AzureKeyVault.Specs.csproj --configuration Release", prepare)
        self.assertIn("Source/Kernel/Storage.MongoDB.Specs/Storage.MongoDB.Specs.csproj", projects)
        self.assertFalse(any(project.startswith("Integration/") for project in projects))

    def test_shared_runner_checks_run_once_off_the_shard_setup_path(self):
        jobs = self.build["jobs"]
        shared = jobs["spec-runner-checks"]
        self.assertEqual([], prerequisites_of(shared))
        self.assertEqual("ubuntu-latest", shared["runs-on"])
        self.assertEqual("10", shared["timeout-minutes"])
        self.assertEqual("needs.already-ran.outputs.skip != 'true'", shared["if"])
        self.assertNotIn("strategy", shared)
        self.assertNotIn("continue-on-error", shared)
        for command in ("node .github/scripts/verify-mixed-specs-collector.mjs",
                        "python3 .github/scripts/test-sql-spec-filter.py"):
            owners = [job_id for job_id, job in jobs.items()
                      for step in job.get("steps", []) if command in step.get("run", "")]
            self.assertEqual(["spec-runner-checks"], owners)
            step = next(step for step in shared["steps"] if step.get("run") == command)
            self.assertNotIn("if", step)
            self.assertNotIn("continue-on-error", step)
        names = [step.get("name") for step in shared["steps"]]
        self.assertLess(names.index("Restore pinned coverage tool"),
                        names.index("Verify real collector exit and deadline cleanup"))

    def test_shared_runner_checks_use_pinned_actions_and_the_same_linux_sdk(self):
        jobs = self.build["jobs"]
        shared = jobs["spec-runner-checks"]
        self.assertEqual({"contents": "read"}, shared["permissions"])
        setup = next(step for step in shared["steps"] if step.get("name") == "Setup .Net")
        shard_setup = next(step for step in jobs["specs-other"]["steps"] if step.get("name") == "Setup .Net")
        self.assertEqual(shard_setup["with"], setup["with"])
        for action in (step["uses"] for step in shared["steps"] if "uses" in step):
            self.assertRegex(action, r"@[a-f0-9]{40}$")

    def test_shard_evaluation_caches_reuse_the_build_key_without_skipping_restore(self):
        jobs = self.build["jobs"]
        build_cache = next(step for step in jobs["dotnet-build"]["steps"]
                           if step.get("name") == "Restore obj cache")
        for job_id, command in (
                ("specs-other", "dotnet restore -p:DisableProxyGenerator=true -p:DisableDockerBuild=true"),
                ("specs-sql", "dotnet restore Source/Kernel/Storage.Sql.Specs/Storage.Sql.Specs.csproj")):
            with self.subTest(job=job_id):
                steps = jobs[job_id]["steps"]
                self.assertFalse(any(step.get("name") == "Cache NuGet packages" for step in steps))
                cache = next(step for step in steps if step.get("name") == "Restore obj cache")
                self.assertEqual("actions/cache/restore@55cc8345863c7cc4c66a329aec7e433d2d1c52a9", cache["uses"])
                self.assertEqual(build_cache["with"], cache["with"])
                restore = next(step for step in steps if step.get("run") == command)
                self.assertNotIn("if", restore)
                self.assertNotIn("continue-on-error", restore)
                self.assertLess(steps.index(cache), steps.index(restore))

    def test_coverage_tool_cache_is_manifest_keyed_and_restore_is_unconditional(self):
        expected = {
            "path": "~/.nuget/packages/dotnet-coverage",
            "key": "dotnet-coverage-${{ runner.os }}-${{ hashFiles('.config/dotnet-tools.json', 'global.json') }}",
        }
        for job_id in ("spec-runner-checks", "specs-other", "specs-sql"):
            with self.subTest(job=job_id):
                steps = self.build["jobs"][job_id]["steps"]
                cache = next(step for step in steps if step.get("name") == "Cache pinned coverage tool")
                self.assertEqual("actions/cache@55cc8345863c7cc4c66a329aec7e433d2d1c52a9", cache["uses"])
                self.assertEqual(expected, cache["with"])
                restore = next(step for step in steps if step.get("name") == "Restore pinned coverage tool")
                self.assertEqual("dotnet tool restore", restore["run"])
                self.assertNotIn("if", restore)
                self.assertNotIn("continue-on-error", restore)
                self.assertLess(steps.index(cache), steps.index(restore))

    def test_specs_gate_rejects_failed_cancelled_skipped_or_absent_shared_runner_checks(self):
        step = self.build["jobs"]["specs"]["steps"][0]
        self.assertEqual("${{ needs.spec-runner-checks.result }}", step["env"]["RUNNER_RESULT"])
        for runner in ("success", "failure", "cancelled", "skipped", ""):
            with self.subTest(runner=runner):
                environment = dict.fromkeys(step["env"], "success")
                environment.update(RUNNER_RESULT=runner, EVENT_NAME="pull_request")
                result = subprocess.run(["bash", "-c", step["run"]], env=environment, check=False)
                self.assertEqual(runner == "success", result.returncode == 0)

    def test_every_job_is_skipped_when_the_workflow_already_succeeded_on_this_commit(self):
        jobs = self.build["jobs"]
        gate = jobs[GATE]
        self.assertEqual({"actions": "read"}, gate["permissions"])
        self.assertEqual("Cratis/Workflows/.github/actions/skip-if-already-ran@main", gate["steps"][0]["uses"])
        self.assertNotIn("with", gate["steps"][0])  # default events: schedule only
        for job_id, job in jobs.items():
            if job_id == GATE:
                continue
            with self.subTest(job=job_id):
                self.assertIn(GATE, job["needs"])
                self.assertIn("needs.already-ran.outputs.skip != 'true'", job["if"])
                everything_else = ConditionContext("schedule", True, {n: "success" for n in prerequisites_of(job)},
                                                   gate_skip="true")
                self.assertFalse(condition_allows(job, everything_else))

    def test_stable_specs_check_requires_every_shard_to_succeed(self):
        aggregate = self.build["jobs"]["specs"]
        self.assertEqual("${{ needs.already-ran.outputs.skip != 'true' && (always()) }}", aggregate["if"])
        self.assertEqual(["wire-compatibility", "grain-compatibility", "package-verification", "package-pack-check", "analyzers", "analyzers-development", "spec-runner-checks", "specs-other", "specs-sql", "specs-net10"],
                         prerequisites_of(aggregate))
        self.assertEqual({"contents": "read", "actions": "read"}, aggregate["permissions"])
        self.assertEqual("Checkout shard contract", aggregate["steps"][1]["name"])
        self.assertEqual("false", aggregate["steps"][1]["with"]["persist-credentials"])
        for index in (1, 3):
            self.assertRegex(aggregate["steps"][index]["uses"], r"@[a-f0-9]{40}$")
        producer = aggregate["steps"][2]
        self.assertEqual("producers", producer["id"])
        self.assertEqual({"GH_TOKEN": "${{ github.token }}"}, producer["env"])
        self.assertEqual("node .github/scripts/spec-shards.mjs --select-producers .ai-work/5501/producers.json", producer["run"])
        download = aggregate["steps"][3]
        self.assertEqual("${{ steps.producers.outputs.artifact_ids }}", download["with"]["artifact-ids"])
        self.assertNotIn("pattern", download["with"])
        self.assertEqual("false", download["with"]["merge-multiple"])
        self.assertEqual("node .github/scripts/spec-shards.mjs --verify-results .ai-work/5501/spec-shard-receipts --producers .ai-work/5501/producers.json",
                         aggregate["steps"][4]["run"])
        self.assertFalse(any("continue-on-error" in step for step in aggregate["steps"]))
        step = aggregate["steps"][0]
        self.assertEqual("${{ needs.specs-other.result }}", step["env"]["OTHER_RESULT"])
        self.assertEqual("${{ needs.specs-sql.result }}", step["env"]["SQL_RESULT"])
        self.assertEqual("${{ needs.wire-compatibility.result }}", step["env"]["WIRE_RESULT"])
        self.assertEqual("${{ needs.grain-compatibility.result }}", step["env"]["GRAIN_RESULT"])
        self.assertEqual("${{ needs.specs-net10.result }}", step["env"]["NET10_RESULT"])
        results = ("success", "failure", "cancelled", "skipped")
        for wire, grain, ordinary, sql, net10 in product(results, repeat=5):
            with self.subTest(wire=wire, grain=grain, ordinary=ordinary, sql=sql, net10=net10):
                result = subprocess.run(["bash", "-c", step["run"]],
                                        env={"WIRE_RESULT": wire, "GRAIN_RESULT": grain,
                                             "OTHER_RESULT": ordinary, "SQL_RESULT": sql,
                                             "NET10_RESULT": net10, "PACKAGE_RESULT": "success", "RUNNER_RESULT": "success",
                                             "ANALYZER_RESULT": "success", "PACK_RESULT": "success",
                                             "DEV_ANALYZER_RESULT": "success", "INTEGRATION_REQUESTED": "true",
                                             "EVENT_NAME": "pull_request"}, check=False)
                self.assertEqual(wire == grain == ordinary == sql == net10 == "success",
                                 result.returncode == 0)
        self.assertEqual("${{ needs.package-verification.result }}", step["env"]["PACKAGE_RESULT"])
        for package in ("failure", "cancelled", "skipped", ""):
            with self.subTest(package=package):
                result = subprocess.run(["bash", "-c", step["run"]],
                                        env={"WIRE_RESULT": "success", "GRAIN_RESULT": "success",
                                             "OTHER_RESULT": "success", "SQL_RESULT": "success",
                                             "NET10_RESULT": "success", "PACKAGE_RESULT": package, "RUNNER_RESULT": "success",
                                             "ANALYZER_RESULT": "success", "PACK_RESULT": "success",
                                             "DEV_ANALYZER_RESULT": "success", "INTEGRATION_REQUESTED": "true",
                                             "EVENT_NAME": "pull_request"}, check=False)
                self.assertNotEqual(0, result.returncode)
        self.assertEqual("${{ needs.analyzers.result }}", step["env"]["ANALYZER_RESULT"])
        for analyzers in ("success", "failure", "cancelled", "skipped", ""):
            with self.subTest(analyzers=analyzers):
                result = subprocess.run(["bash", "-c", step["run"]],
                                        env={"WIRE_RESULT": "success", "GRAIN_RESULT": "success",
                                             "OTHER_RESULT": "success", "SQL_RESULT": "success",
                                             "NET10_RESULT": "success", "PACKAGE_RESULT": "success", "RUNNER_RESULT": "success",
                                             "ANALYZER_RESULT": analyzers, "PACK_RESULT": "success",
                                             "DEV_ANALYZER_RESULT": "success", "INTEGRATION_REQUESTED": "true",
                                             "EVENT_NAME": "pull_request"}, check=False)
                self.assertEqual(analyzers == "success", result.returncode == 0)
        self.assertEqual("${{ needs.analyzers-development.result }}", step["env"]["DEV_ANALYZER_RESULT"])
        self.assertEqual("${{ inputs.integration_requested }}", step["env"]["INTEGRATION_REQUESTED"])
        # The DEVELOPMENT analysis must pass when it ran; it may be skipped only on a pull request that did not
        # request integration (the same coverage as the DEVELOPMENT builds), never on a push or schedule.
        for dev, event, requested in product(("success", "failure", "cancelled", "skipped", ""),
                                             ("pull_request", "push", "schedule"), ("true", "false", "")):
            with self.subTest(dev=dev, event=event, requested=requested):
                result = subprocess.run(["bash", "-c", step["run"]],
                                        env={"WIRE_RESULT": "success", "GRAIN_RESULT": "success",
                                             "OTHER_RESULT": "success", "SQL_RESULT": "success",
                                             "NET10_RESULT": "success", "PACKAGE_RESULT": "success", "RUNNER_RESULT": "success",
                                             "ANALYZER_RESULT": "success", "PACK_RESULT": "success",
                                             "DEV_ANALYZER_RESULT": dev, "INTEGRATION_REQUESTED": requested,
                                             "EVENT_NAME": event}, check=False)
                expected = dev == "success" or (dev == "skipped" and event == "pull_request" and requested != "true")
                self.assertEqual(expected, result.returncode == 0)

    def test_integration_does_not_wait_for_the_development_analysis(self):
        jobs = self.build["jobs"]
        for job_id in ("integration", "integration-api", "mongodb", "neo4j", "dotnet-build-development",
                       "dotnet-build-development-requested"):
            with self.subTest(job=job_id):
                self.assertNotIn("analyzers-development", prerequisites_of(jobs[job_id]))

    def test_development_paths_preserve_steps_permissions_and_artifact(self):
        jobs = self.build["jobs"]
        parallel = jobs["dotnet-build-development"]
        requested = jobs["dotnet-build-development-requested"]
        self.assertEqual("needs.already-ran.outputs.skip != 'true' && (github.event_name != 'pull_request')",
                         parallel["if"])
        self.assertEqual("needs.already-ran.outputs.skip != 'true' && "
                         "(github.event_name == 'pull_request' && inputs.integration_requested)",
                         requested["if"])
        # The compatibility gates run beside the builds, not in front of them; the `specs` aggregate
        # still requires them to be green even though integration starts independently.
        self.assertEqual([], prerequisites_of(parallel))
        # The requested PR build and its integration consumers run in parallel with the specs.
        self.assertEqual([], prerequisites_of(requested))
        self.assertEqual(["wire-compatibility", "grain-compatibility", "package-verification", "package-pack-check", "analyzers", "analyzers-development", "spec-runner-checks", "specs-other", "specs-sql", "specs-net10"],
                         prerequisites_of(jobs["specs"]))
        for job_id in ("specs-other", "specs-sql"):
            self.assertEqual(["dotnet-build"], prerequisites_of(jobs[job_id]))
        self.assertEqual([], prerequisites_of(jobs["dotnet-build"]))
        for key in ("steps", "permissions", "runs-on", "timeout-minutes"):
            self.assertEqual(parallel[key], requested[key], key)
        steps = requested["steps"]
        self.assertEqual(8, len(steps))
        build = next(step for step in steps if step.get("name") == "Build with DEVELOPMENT symbol")
        self.assertEqual("dotnet build --configuration Release -p:EnableDevelopmentSymbol=true "
                         "-p:DisableProxyGenerator=true -p:DisableDockerBuild=true -p:RunAnalyzers=false", build["run"])
        # The full build-output-development tarball had no reader (#5866); only the per-project pack remains.
        self.assertEqual("Pack per-project integration build output", steps[-1]["name"])
        self.assertEqual({"prefix": "build-output-development"}, steps[-1]["with"])
        self.assertFalse([step for step in steps if "DEVELOPMENT build output" in step.get("name", "")])
        self.assertEqual("build-output-development", jobs["integration"]["with"]["build-output-artifact"])
        self.assertEqual("${{ needs.dotnet-build.outputs.chronicle-image }}",
                         jobs["integration"]["with"]["chronicle-image"])

    def test_ci_builds_are_stamped_before_their_first_dotnet_build(self):
        build_jobs = {
            "dotnet-build": self.build["jobs"]["dotnet-build"],
            "dotnet-build-development": self.build["jobs"]["dotnet-build-development"],
            "dotnet-build-development-requested": self.build["jobs"]["dotnet-build-development-requested"],
            "hot-core build": self.hot_core["jobs"]["build"],
        }
        for name, job in build_jobs.items():
            with self.subTest(job=name):
                steps = job["steps"]
                stamp = next(i for i, step in enumerate(steps) if step.get("name") == "Stamp the build version")
                first_build = next(i for i, step in enumerate(steps) if "dotnet build" in step.get("run", ""))
                self.assertLess(stamp, first_build)
                self.assertEqual('python3 .github/scripts/derive-build-version.py >> "$GITHUB_ENV"',
                                 steps[stamp]["run"])
        steps = build_jobs["dotnet-build"]["steps"]
        names = [step.get("name") for step in steps]
        self.assertLess(names.index("Build"), names.index("Assert the build carries the stamped version"))

    def test_development_eligibility_for_specs_success_failure_cancel_and_skip(self):
        jobs = self.build["jobs"]
        states = ("success", "failure", "cancelled", "skipped")
        for event, requested, specs, wire, grain in product(
                ("pull_request", "schedule", "workflow_dispatch"), (False, True), states, states, states):
            results = {"wire-compatibility": wire, "grain-compatibility": grain, "specs": specs}
            context = ConditionContext(event, requested, results)
            with self.subTest(event=event, requested=requested, specs=specs, wire=wire, grain=grain):
                # The builds do not wait for the compatibility gates; `specs` still requires them.
                self.assertEqual(event != "pull_request",
                                 condition_allows(jobs["dotnet-build-development"], context))
                self.assertEqual(event == "pull_request" and requested,
                                 condition_allows(jobs["dotnet-build-development-requested"], context))

    def test_integration_requires_selected_output_but_allows_skipped_sibling(self):
        job = self.build["jobs"]["integration"]
        self.assertEqual({"dotnet-build", "dotnet-build-development",
                          "dotnet-build-development-requested", "integration-preflight"}, set(prerequisites_of(job)))
        states = ("success", "failure", "cancelled", "skipped")
        for event, requested, specs, development, release, cancelled in product(
                ("pull_request", "schedule", "workflow_dispatch"), (False, True),
                states, states, states, (False, True)):
            is_pr = event == "pull_request"
            results = {"dotnet-build": release, "specs": specs, "integration-preflight": "success",
                       "dotnet-build-development": "skipped" if is_pr else development,
                       "dotnet-build-development-requested": development if is_pr else "skipped"}
            expected = (not cancelled and release == "success" and development == "success"
                        and (not is_pr or requested))
            with self.subTest(event=event, requested=requested, results=results, cancelled=cancelled):
                context = ConditionContext(event, requested, results, cancelled)
                self.assertEqual(expected, condition_allows(job, context))
        dependabot = ConditionContext("schedule", False, {name: "success" for name in prerequisites_of(job)},
                                      actor="dependabot[bot]")
        self.assertFalse(condition_allows(job, dependabot))

    def test_coverage_cannot_be_cached_if_any_integration_dependency_failed_or_was_skipped(self):
        coverage = self.build["jobs"]["coverage-merge-and-cache"]
        self.assertEqual({"specs", "integration", "integration-api", "mongodb", "neo4j", "coverage-partial"},
                         set(prerequisites_of(coverage)))
        self.assertIn("github.event_name != 'pull_request_target'", coverage["if"])
        self.assertIn("!cancelled()", coverage["if"])
        for dependency in prerequisites_of(coverage):
            self.assertIn(f"needs.{dependency}.result == 'success'", coverage["if"])

    def test_coverage_allows_successful_paths_despite_skipped_development_ancestor(self):
        jobs = self.build["jobs"]
        coverage = jobs["coverage-merge-and-cache"]
        ancestors = dependency_ancestors(jobs, "coverage-merge-and-cache")
        self.assertIn("dotnet-build-development", ancestors)
        self.assertIn("dotnet-build-development-requested", ancestors)
        # Model transitive implicit-success propagation without claiming to emulate
        # GitHub's scheduler. Explicit status functions must bypass this restriction.
        modeled_job = dict(coverage, needs=sorted(ancestors))
        for event in ("pull_request", "schedule", "workflow_dispatch"):
            results = dict.fromkeys(ancestors, "success")
            sibling = ("dotnet-build-development" if event == "pull_request"
                       else "dotnet-build-development-requested")
            results[sibling] = "skipped"
            context = ConditionContext(event, True, results)
            with self.subTest(event=event):
                self.assertTrue(condition_allows(modeled_job, context))
                # Seed the old guard: this fixture must detect the skipped ancestor.
                old_guard = dict(modeled_job, **{"if": "github.event_name != 'pull_request_target'"})
                self.assertFalse(condition_allows(old_guard, context))

    def test_coverage_rejects_incomplete_cancelled_ordinary_and_dependabot_runs(self):
        coverage = self.build["jobs"]["coverage-merge-and-cache"]
        states = ("success", "failure", "cancelled", "skipped", "")
        for event, cancelled, results in product(
                ("pull_request", "schedule", "workflow_dispatch", "pull_request_target"),
                (False, True), product(states, repeat=len(prerequisites_of(coverage)))):
            prerequisites = dict(zip(prerequisites_of(coverage), results))
            context = ConditionContext(event, True, prerequisites, cancelled)
            expected = (event != "pull_request_target" and not cancelled
                        and all(result == "success" for result in results))
            with self.subTest(event=event, cancelled=cancelled, results=prerequisites):
                self.assertEqual(expected, condition_allows(coverage, context))
        # Ordinary PRs skip integration; Dependabot also skips the matrix. Keep
        # their existing coverage behavior through immediate prerequisite results.
        for actor in ("contributor", "dependabot[bot]"):
            results = dict.fromkeys(prerequisites_of(coverage), "success")
            results["integration"] = "skipped"
            context = ConditionContext("pull_request", False, results, actor=actor)
            self.assertFalse(condition_allows(coverage, context))


ROLLING_DELIVERY_DIAGNOSTIC_REBUILD = "Build isolated rolling delivery diagnostic candidate"


class IntegrationSingleBuildContracts(unittest.TestCase):
    def test_every_lane_consumes_current_run_outputs_without_a_fallback_build(self):
        jobs = workflow("integration.yml")["jobs"]
        lanes = ("client", "kernel", "clustering", "sql-clustering")
        for lane in lanes:
            with self.subTest(lane=lane):
                steps = jobs[f"{lane}-integration-specs"]["steps"]
                download = next(step for step in steps if step.get("uses") == "actions/download-artifact@v8")
                # Every lane downloads only its own project's artifact; the SQL clustering one also carries the
                # stamped client output that the RollingUpgrade provider reads.
                suffix = "-sqlclustering" if lane == "sql-clustering" else f"-{lane}"
                self.assertEqual({"name": "${{ inputs.build-output-artifact }}" + suffix}, download["with"])
                extract = next(step for step in steps if step["name"] == "Extract build output")
                self.assertEqual('tar -I zstd -xf "${BUILD_OUTPUT_ARTIFACT}' + suffix + '.tar.zst"', extract["run"])
                self.assertLess(steps.index(download), steps.index(extract))
                self.assertFalse(any("cache" in step.get("uses", "") for step in steps))
                for step in steps:
                    command = step.get("run", "")
                    if lane == "sql-clustering" and step.get("name") == ROLLING_DELIVERY_DIAGNOSTIC_REBUILD:
                        # #5300 needs a compile-time-enabled diagnostic variant; the normal build artifact must
                        # remain diagnostics-free. Pin the entire script, including provenance and IL verification,
                        # so only these two isolated builds are allowed, never another build/publish/pack/run/msbuild.
                        self.assertEqual("matrix.provider == 'RollingUpgrade'", step.get("if"))
                        self.assertEqual(
                            'set -euo pipefail\n'
                            'printf \'diagnostic-source=%s client-version=%s artifacts=%s\\n\' '
                            '"$(git rev-parse HEAD)" "$CRATIS_CHRONICLE_BUILD_VERSION" '
                            '"$RUNNER_TEMP/rolling-delivery-diagnostics"\n'
                            'dotnet build .github/scripts/rolling-delivery-il/RollingDeliveryIl.csproj '
                            '-c Release -warnaserror \\\n'
                            '  --artifacts-path "$RUNNER_TEMP/rolling-il-verifier" '
                            '-o "$RUNNER_TEMP/rolling-il-tool"\n'
                            'dotnet build Integration/SqlClustering/SqlClustering.csproj '
                            '-c Release -warnaserror \\\n'
                            '  -p:EnableDevelopmentSymbol=true -p:DisableProxyGenerator=true '
                            '-p:DisableDockerBuild=true \\\n'
                            '  -p:Version="$CRATIS_CHRONICLE_BUILD_VERSION" '
                            '-p:EnableRollingDeliveryDiagnostics=true \\\n'
                            '  --artifacts-path "$RUNNER_TEMP/rolling-delivery-diagnostics"\n'
                            'dotnet "$RUNNER_TEMP/rolling-il-tool/RollingDeliveryIl.dll" \\\n'
                            '  Source/Clients/DotNET/bin/Release/net11.0/Cratis.Chronicle.dll \\\n'
                            '  --enabled "$RUNNER_TEMP/rolling-delivery-diagnostics/bin/DotNET/'
                            'release/Cratis.Chronicle.dll"\n'
                            'grep -a -F -q -- "$CRATIS_CHRONICLE_BUILD_VERSION" '
                            '"$RUNNER_TEMP/rolling-delivery-diagnostics/bin/DotNET/release/Cratis.Chronicle.dll"\n',
                            command)
                        continue
                    self.assertNotRegex(command, r"dotnet\s+(build|publish|run|msbuild)\b|GenerateProtoFiles")

        producers = workflow("dotnet-build.yml")["jobs"]
        for name in ("dotnet-build-development", "dotnet-build-development-requested"):
            steps = producers[name]["steps"]
            self.assertFalse([step for step in steps if step["name"] in ("Pack DEVELOPMENT build output", "Upload DEVELOPMENT build output")])
            per_project = next(step for step in steps if step["name"] == "Pack per-project integration build output")
            self.assertEqual("./.github/actions/pack-integration-output", per_project["uses"])
            self.assertEqual({"prefix": "build-output-development"}, per_project["with"])
        hot_core = workflow("hot-core-gate.yml")["jobs"]["build"]["steps"]
        per_project = next(step for step in hot_core if step["name"] == "Pack per-project integration build output")
        self.assertEqual({"prefix": "hot-core-build-output"}, per_project["with"])

    def test_per_project_artifacts_are_packed_for_exactly_the_lanes_that_download_them(self):
        action = (WORKFLOWS.parents[0] / "actions/pack-integration-output/action.yml").read_text(encoding="utf-8")
        self.assertIn("for project in Client Kernel Clustering SqlClustering; do", action)
        self.assertIn("Source/Clients/DotNET/bin/Release/net11.0", action)
        self.assertIn('test -d "Integration/$project/bin/Release/net11.0"', action)
        self.assertIn('paths=("Integration/$project/bin")', action)
        self.assertIn('tar -I \'zstd -T0\' -cf "${PREFIX}-${project,,}.tar.zst" "${paths[@]}"', action)
        for lane in ("client", "kernel", "clustering", "sqlclustering"):
            self.assertIn("name: ${{ inputs.prefix }}-" + lane, action)
        self.assertEqual(4, action.count("if-no-files-found: error"))

    def test_sql_clustering_artifact_carries_what_the_lane_reads(self):
        action = (WORKFLOWS.parents[0] / "actions/pack-integration-output/action.yml").read_text(encoding="utf-8")
        pack = next(step["run"] for step in yaml.safe_load(action)["runs"]["steps"] if step["name"].startswith("Pack"))
        self.assertIn("set -euo pipefail", pack)
        # The stamped client the RollingUpgrade step greps must be in the tarball, and its absence must fail closed.
        self.assertIn('test -d "Source/Clients/DotNET/bin/Release/net11.0"', pack)
        self.assertIn('if [ "$project" = SqlClustering ]; then', pack)
        self.assertIn('paths+=("Source/Clients/DotNET/bin/Release/net11.0")', pack)
        self.assertEqual(2, pack.count("exit 1"))
        steps = workflow("integration.yml")["jobs"]["sql-clustering-integration-specs"]["steps"]
        stamp = next(step for step in steps if step["name"] == "Read the stamped build version")
        self.assertIn("Source/Clients/DotNET/bin/Release/net11.0/Cratis.Chronicle.dll", stamp["run"])
        for step in steps:
            if step.get("uses") == "actions/download-artifact@v8":
                # The saved kernel image is the only other artifact this lane reads.
                expected = ("${{ inputs.chronicle-image-artifact }}" if step["name"] == "Download Chronicle image"
                            else "${{ inputs.build-output-artifact }}-sqlclustering")
                self.assertEqual(expected, step["with"]["name"])
            self.assertNotRegex(step.get("run", ""), r'BUILD_OUTPUT_ARTIFACT\}\.tar')

    def test_restore_and_coverage_tool_restore_run_together_and_fail_closed(self):
        jobs = workflow("integration.yml")["jobs"]
        for lane, project in (("client", "Client"), ("kernel", "Kernel"), ("clustering", "Clustering")):
            with self.subTest(lane=lane):
                steps = jobs[f"{lane}-integration-specs"]["steps"]
                self.assertFalse([s for s in steps if s.get("name") == "Restore pinned coverage tool"])
                both = [s for s in steps if "dotnet tool restore" in s.get("run", "")
                        and f"dotnet restore Integration/{project}/{project}.csproj" in s.get("run", "")]
                self.assertEqual(1, len(both))
                run = both[0]["run"]
                self.assertIn("dotnet tool restore &", run)
                self.assertIn(f"dotnet restore Integration/{project}/{project}.csproj &", run)
                self.assertEqual(2, run.count("wait "))
                self.assertNotIn("set -e\n", run)
                self.assertNotIn("continue-on-error", both[0])
                self.assertNotIn("if", both[0])

    def test_every_batched_lane_keeps_a_per_member_zero_test_guard(self):
        jobs = workflow("integration.yml")["jobs"]
        for lane in ("client", "kernel", "clustering"):
            with self.subTest(lane=lane):
                steps = jobs[f"{lane}-integration-specs"]["steps"]
                guard = next(step for step in steps if step.get("uses") == "./.github/actions/assert-tests-ran")
                self.assertEqual("${{ matrix.members }}", guard["with"]["prefixes"])

    def test_hot_core_producer_prefix_matches_the_artifact_the_integration_call_consumes(self):
        hot_core = workflow("hot-core-gate.yml")["jobs"]
        steps = hot_core["build"]["steps"]
        per_project = next(step for step in steps if step.get("name") == "Pack per-project integration build output")
        self.assertEqual("./.github/actions/pack-integration-output", per_project["uses"])
        consumer = next(job for job in hot_core.values() if job.get("uses", "").endswith("integration.yml"))
        self.assertEqual(consumer["with"]["build-output-artifact"], per_project["with"]["prefix"])

    def test_rolling_upgrade_reads_and_checks_the_stamped_build_version(self):
        jobs = workflow("integration.yml")["jobs"]
        steps = jobs["sql-clustering-integration-specs"]["steps"]
        self.assertEqual(steps, jobs["sql-clustering-rolling-upgrade"]["steps"])
        extract = next(step for step in steps if step["name"] == "Extract build output")
        stamp = next(step for step in steps if step["name"] == "Read the stamped build version")
        self.assertEqual(steps.index(extract) + 1, steps.index(stamp))
        self.assertEqual("matrix.provider == 'RollingUpgrade'", stamp.get("if"))
        # The version is read from the downloaded client, never derived again: a release tagged between
        # the build and this job would otherwise change the derived base version.
        self.assertNotIn("derive-build-version", stamp["run"])

        def run_stamp(client_bytes):
            with tempfile.TemporaryDirectory() as root:
                dll = Path(root) / "Source/Clients/DotNET/bin/Release/net11.0/Cratis.Chronicle.dll"
                dll.parent.mkdir(parents=True)
                dll.write_bytes(client_bytes)
                github_env = Path(root) / "github_env"
                github_env.write_text("")
                result = subprocess.run(["bash", "-c", stamp["run"]], cwd=root, capture_output=True, text=True,
                                        env={**os.environ, "GITHUB_RUN_NUMBER": "1056", "GITHUB_ENV": str(github_env)})
                return result.returncode, github_env.read_text()

        code, env = run_stamp(b"\x00InformationalVersion\x0019.154.0-ci-1056+abc\x0019.153.0-ci-10567\x00")
        self.assertEqual(0, code)
        self.assertEqual("CRATIS_CHRONICLE_BUILD_VERSION=19.154.0-ci-1056\n", env)
        self.assertNotEqual(0, run_stamp(b"\x00no stamped version here\x00")[0])
        self.assertNotEqual(0, run_stamp(b"\x0019.154.0-ci-1056\x0019.155.0-ci-1056\x00")[0])
        for step in steps:
            self.assertNotIn("CRATIS_CHRONICLE_" + "CLIENT_VERSION", step.get("run", ""))

    def test_effective_test_arguments_survive_every_retry_and_missing_outputs(self):
        root = WORKFLOWS.parents[1]
        jobs = workflow("integration.yml")["jobs"]
        union = "FullyQualifiedName~Example.A.|FullyQualifiedName~Example.B."
        bindings = {"matrix.filter": union, "matrix.namespace": "Example.Namespace",
                    "matrix.provider": "PostgreSql"}
        for lane in ("client", "kernel", "clustering", "sql-clustering"):
            steps = jobs[f"{lane}-integration-specs"]["steps"]
            command = next(step["run"] for step in steps
                           if step["name"].startswith(("Run Client", "Run Kernel", "Run Clustering", "Run SQL clustering")))
            command = re.sub(r"\$\{\{ (.*?) \}\}", lambda match: bindings[match[1]], command)
            expected_filter = ("FullyQualifiedName~Cratis.Chronicle.Integration.SqlClustering.PostgreSql"
                               if lane == "sql-clustering" else union)
            for missing in (False, True):
                with self.subTest(lane=lane, missing=missing), tempfile.TemporaryDirectory() as directory:
                    path = Path(directory)
                    fake = path / "node"
                    fake.write_text("""#!/usr/bin/env python3
import json, os, pathlib, sys
args = sys.argv[1:]
log = pathlib.Path(os.environ['CALLS'])
calls = json.loads(log.read_text()) if log.exists() else []
calls.append(args)
log.write_text(json.dumps(calls))
if os.environ['MISSING'] == '1':
    sys.exit(1)
results = pathlib.Path(args[args.index('--results-directory') + 1])
results.mkdir(parents=True, exist_ok=True)
outcomes = {'A': 'Failed' if len(calls) < 3 else 'Passed',
            'B': 'Failed' if len(calls) < 2 else 'Passed'}
(results / 'results.trx').write_text(
    '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">' +
    ''.join('<UnitTestResult testName="Example.' + name + '.should_work" outcome="' + outcome + '" />'
            for name, outcome in outcomes.items()) + '</TestRun>')
sys.exit(1 if 'Failed' in outcomes.values() else 0)
""", encoding="utf-8")
                    fake.chmod(0o755)
                    env = dict(os.environ, PATH=f"{path}{os.pathsep}{os.environ['PATH']}",
                               CALLS=str(path / "calls.json"), MISSING=str(int(missing)),
                               TEST_RESULTS_DIR=str(path / "results"), TEST_MAX_ATTEMPTS="3")
                    # SQL clustering intentionally has no retry wrapper.
                    if lane == "sql-clustering":
                        command_to_run = command.replace("--results-directory coverage-results",
                                                         f"--results-directory {shlex.quote(str(path / 'results'))}")
                    else:
                        command_to_run = command
                    result = subprocess.run(["bash", "-c", command_to_run], cwd=root, env=env,
                                            capture_output=True, text=True, check=False)
                    calls = json.loads((path / "calls.json").read_text())
                    count = 1 if missing or lane == "sql-clustering" else 3
                    self.assertEqual(count, len(calls), result.stdout + result.stderr)
                    self.assertEqual(0 if not missing and count == 3 else 1, result.returncode)
                    self.assert_test_arguments(lane, calls, expected_filter)

    def assert_test_arguments(self, lane, calls, expected_filter):
        project = "SqlClustering" if lane == "sql-clustering" else lane.title()
        for index, args in enumerate(calls):
            self.assertEqual([".github/scripts/run-spec-project.mjs", "--project", f"Integration/{project}/{project}.csproj"], args[:3])
            self.assertEqual(lane != "sql-clustering", "--coverage" in args)
            self.assertNotIn("--selection", args)
            self.assertIn("--results-directory", args)
            retry_filters = ["FullyQualifiedName=Example.A.should_work|FullyQualifiedName=Example.B.should_work",
                             "FullyQualifiedName=Example.A.should_work"]
            self.assertEqual(expected_filter if index == 0 else retry_filters[index - 1],
                             args[args.index("--filter") + 1])

    def test_only_rolling_upgrade_is_gated_and_other_sql_lanes_are_unchanged(self):
        jobs = workflow("integration.yml")["jobs"]
        ordinary = jobs["sql-clustering-integration-specs"]
        rolling = jobs["sql-clustering-rolling-upgrade"]
        self.assertEqual(["PostgreSql", "SqlServer"], ordinary["strategy"]["matrix"]["provider"])
        self.assertEqual("needs.discover.outputs.sql-run == 'true'", ordinary["if"])
        self.assertEqual(["RollingUpgrade"], rolling["strategy"]["matrix"]["provider"])
        self.assertEqual("needs.discover.outputs.rolling-upgrade-enabled == 'true' && needs.discover.outputs.sql-run == 'true'",
                         rolling["if"])
        self.assertEqual(["discover"], rolling["needs"])
        self.assertEqual(ordinary["steps"], rolling["steps"])
        self.assertEqual(ordinary["timeout-minutes"], rolling["timeout-minutes"])
        self.assertEqual("${{ steps.exclusions.outputs.rolling-upgrade-enabled }}",
                         jobs["discover"]["outputs"]["rolling-upgrade-enabled"])
        report = next(step for step in jobs["discover"]["steps"] if step.get("id") == "exclusions")
        self.assertEqual("python3 .github/scripts/integration_lane_exclusions.py", report["run"])

    def test_rolling_upgrade_skips_only_listed_releases_and_each_names_why(self):
        root = WORKFLOWS.parents[1]
        listed = root / ".github/rolling-upgrade-unusable-releases.txt"
        step = next(step for step in workflow("integration.yml")["jobs"]["sql-clustering-rolling-upgrade"]["steps"]
                    if step.get("name") == "Resolve previous release image")
        self.assertIn(".github/rolling-upgrade-unusable-releases.txt", step["run"])
        for line in listed.read_text().splitlines():
            if not line.strip() or line.startswith("#"):
                continue
            with self.subTest(line=line):
                self.assertRegex(line, r"^v\d+\.\d+\.\d+ # .*\(#\d+\)$",
                                 "Each unusable release is one tag with the reason and its issue")
        tags = "v19.116.0-rc.1\nv19.115.0\nv19.114.4\nv19.113.0\n"
        cases = (
            ("v19.115.0 # broken (#1)\n", "", ["19.114.4", "19.113.0"]),
            ("# none\n", "", ["19.115.0", "19.114.4", "19.113.0"]),
            ("# none\n", "v19.114.4 stop-start\n", ["19.115.0"]),
        )
        for contents, waivers, expected in cases:
            with self.subTest(contents=contents, waivers=waivers), tempfile.TemporaryDirectory() as directory:
                path = Path(directory)
                (path / ".github").mkdir()
                (path / ".github/rolling-upgrade-unusable-releases.txt").write_text(contents)
                (path / ".github/grain-compatibility-waivers.txt").write_text(waivers)
                exported = path / "github-env"
                calls = path / "candidates"
                script = r'''
 git() {
     [[ "$*" == "tag --merged HEAD --sort=-version:refname --list v*" ]] || return 2
     printf '%s' "$TAGS"
 }
 node() {
     shift
     printf '%s\n' "$@" > "$CANDIDATES"
     printf '%s\n' "${@: -1}"
 }
 ''' + step["run"]
                result = subprocess.run(["bash", "-c", script], cwd=directory,
                                        env={**os.environ, "TAGS": tags, "GITHUB_ENV": str(exported),
                                             "CANDIDATES": str(calls)},
                                        capture_output=True, text=True, check=False)
                self.assertEqual(0, result.returncode, result.stderr)
                image_tags = [f"{tag}-development-slim" for tag in expected]
                self.assertEqual(image_tags, calls.read_text().splitlines())
                self.assertEqual(f"CRATIS_CHRONICLE_PREVIOUS_IMAGE=cratis/chronicle:{image_tags[-1]}\n",
                                 exported.read_text())

    def test_declaration_is_visible_and_one_line_removal_reenables_the_job(self):
        for declarations in (exclusions.EXCLUDED_LANES.copy(), {}):
            with self.subTest(declarations=declarations), tempfile.TemporaryDirectory() as directory:
                summary, output = Path(directory) / "summary", Path(directory) / "output"
                with patch.dict(exclusions.EXCLUDED_LANES, declarations, clear=True), \
                        patch.object(exclusions, "waived_previous_release", return_value=None), \
                        patch.dict(os.environ, GITHUB_STEP_SUMMARY=str(summary), GITHUB_OUTPUT=str(output)):
                    exclusions.main()
                self.assertEqual(f"rolling-upgrade-enabled={str('RollingUpgrade' not in declarations).lower()}\n",
                                 output.read_text())
                for lane, reason in declarations.items():
                    self.assertIn(f"Skipped integration lane {lane} (explicitly excluded): {reason}",
                                  summary.read_text())
                    for issue in (5300, 5350):
                        self.assertIn(f"https://github.com/Cratis/Chronicle/issues/{issue}", reason)

    def test_waived_previous_release_skips_the_lane_with_a_log_line_and_others_still_run(self):
        tags = ["v19.114.4", "v19.115.0", "v19.116.0"]
        waivers = "# comment\nv19.116.0 Grain contracts changed. Requires a stop-start deploy.\n"
        for waivers_text, unusable, expected in ((waivers, "", "v19.116.0"), ("# none\n", "", None),
                                                 (waivers, "v19.116.0 # broken (#1)\n", None)):
            with self.subTest(waivers=waivers_text, unusable=unusable):
                self.assertEqual(expected, exclusions.waived_release(tags, unusable, waivers_text))
        with tempfile.TemporaryDirectory() as directory:
            summary, output = Path(directory) / "summary", Path(directory) / "output"
            with patch.object(exclusions, "waived_previous_release", return_value="v19.116.0"), \
                    patch.dict(os.environ, GITHUB_STEP_SUMMARY=str(summary), GITHUB_OUTPUT=str(output)):
                exclusions.main()
            self.assertEqual("rolling-upgrade-enabled=false\n", output.read_text())
            self.assertIn("Skipped integration lane RollingUpgrade (stop-start release): v19.116.0", summary.read_text())

    def test_declaration_must_be_removed_when_its_specs_are_reenabled(self):
        self.assertLessEqual(set(exclusions.EXCLUDED_LANES), {"RollingUpgrade"})
        for lane in exclusions.EXCLUDED_LANES:
            files = (WORKFLOWS.parents[1] / "Integration/SqlClustering" / lane).glob("*.cs")
            attributes = [attribute for file in files for attribute in
                          re.findall(r"\[(?:Fact|Theory)([^\]]*)\]", file.read_text())]
            self.assertTrue(attributes, "An exclusion must still refer to actual specs")
            self.assertTrue(all(re.search(r'Skip\s*=\s*"[^\"]+"', attribute) for attribute in attributes),
                            "Remove the lane exclusion when its specs are re-enabled")

    def test_undeclared_zero_execution_still_fails_for_every_sql_lane(self):
        root = WORKFLOWS.parents[1]
        for lane in ("PostgreSql", "SqlServer", "RollingUpgrade"):
            for executed in (0, 1):
                with self.subTest(lane=lane, executed=executed):
                    outcome = "Passed" if executed else "NotExecuted"
                    trx = ('<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
                           f'<UnitTestResult testId="1" testName="{lane}.should_work" outcome="{outcome}" />'
                           f'<Counters total="1" executed="{executed}" passed="{executed}" failed="0" error="0" />'
                           f'<UnitTest id="1"><TestMethod className="{lane}" name="should_work" /></UnitTest></TestRun>')
                    result = subprocess.run(["node", "--input-type=module", "-e",
                                             "import { validateTrx } from './.github/scripts/mixed-specs-results.mjs';"
                                             "validateTrx(process.argv[1]);", trx],
                                            cwd=root, capture_output=True, text=True, check=False)
                    self.assertEqual(0 if executed else 1, result.returncode, result.stderr)
                    if not executed:
                        self.assertIn("TRX executed no tests", result.stderr)


class for_parallel_requested_integration(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.jobs = workflow("dotnet-build.yml")["jobs"]

    def test_no_lane_waits_for_specs_even_indirectly(self):
        for lane in ("integration", "integration-api", "mongodb", "neo4j"):
            with self.subTest(lane=lane):
                job = self.jobs[lane]
                self.assertNotIn("specs", dependency_ancestors(self.jobs, lane))
                self.assertIn("dotnet-build", prerequisites_of(job))
                self.assertNotIn("needs.specs", job["if"])

    def test_small_lanes_require_a_successful_build_and_a_requested_pr(self):
        states = ("success", "failure", "cancelled", "skipped")
        for lane, event, requested, build, cancelled, skip in product(
                ("integration-api", "mongodb", "neo4j"),
                ("pull_request", "schedule", "workflow_dispatch"),
                (False, True), states, (False, True), ("false", "true")):
            job = self.jobs[lane]
            results = dict.fromkeys(prerequisites_of(job), "success")
            results.update({"dotnet-build": build, "specs": "failure"})
            context = ConditionContext(event, requested, results, cancelled, gate_skip=skip)
            expected = (skip != "true" and not cancelled and build == "success"
                        and (event != "pull_request" or requested))
            with self.subTest(lane=lane, context=context):
                self.assertEqual(expected, condition_allows(job, context))

    def test_green_lanes_cannot_cache_coverage_when_specs_are_red(self):
        coverage = self.jobs["coverage-merge-and-cache"]
        results = dict.fromkeys(prerequisites_of(coverage), "success")
        results["specs"] = "failure"
        self.assertFalse(condition_allows(coverage, ConditionContext("pull_request", True, results)))

    def test_requested_verdict_rejects_a_failed_reusable_call_even_with_green_lanes(self):
        # A red specs aggregate fails the reusable call; the verdict checks that call, not just its lanes.
        verdict = workflow("requested-integration.yml")["jobs"]["hot-core-gate-requested"]
        decide = next(step for step in verdict["steps"] if step.get("name") == "Decide")
        self.assertEqual("${{ needs.requested-integration.result }}", decide["env"]["INTEGRATION"])
        self.assertIn('if [ "$INTEGRATION" != "success" ]; then\n'
                      '  echo "::error::Requested integration did not pass ($INTEGRATION)."\n'
                      '  exit 1', decide["run"])

    def test_client_integration_lanes_keep_crash_minidumps_even_when_a_retry_passes(self):
        # Cratis/Chronicle#5630: the test host intermittently dies with SIGSEGV and no dump was kept.
        steps = workflow("integration.yml")["jobs"]["client-integration-specs"]["steps"]
        run = next(step for step in steps if step.get("name", "").startswith("Run Client integration tests"))
        env = run["env"]
        self.assertEqual("1", env["DOTNET_DbgEnableMiniDump"])
        self.assertEqual("1", env["DOTNET_DbgMiniDumpType"])
        self.assertTrue(env["DOTNET_DbgMiniDumpName"].startswith("${{ runner.temp }}/crash-dumps/"))
        self.assertIn('mkdir -p "$RUNNER_TEMP/crash-dumps"', run["run"])
        upload = next(step for step in steps if step.get("name") == "Upload crash dumps")
        self.assertEqual("always()", upload["if"])  # a retried crash leaves the job green
        self.assertEqual("${{ runner.temp }}/crash-dumps/", upload["with"]["path"])
        self.assertEqual("ignore", upload["with"]["if-no-files-found"])


if __name__ == "__main__":
    unittest.main()
