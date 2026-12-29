#!/usr/bin/env python3
# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

"""Specs for generate-integration-matrix.py.

The matrix generator decides what every requested pull-request and nightly run
actually verifies, so a silent change in what it selects is a silent change in
coverage. These specs pin the selection rules -- what a labeled pull request covers,
what --all-providers covers, that an explicit --databases set is honored, and
that an unknown backend fails loudly rather than quietly yielding nothing.

Run with: python3 .github/scripts/test-generate-integration-matrix.py
(from the repository root, which is where the generator reads Integration/Client).
"""

import argparse
import importlib.util
import json
import os
from statistics import median
import subprocess
import sys
import tempfile
import unittest

SCRIPT_DIRECTORY = os.path.dirname(os.path.abspath(__file__))
SCRIPT = os.path.join(SCRIPT_DIRECTORY, "generate-integration-matrix.py")
REPOSITORY_ROOT = os.path.dirname(os.path.dirname(SCRIPT_DIRECTORY))


def _load():
    """Import the generator, whose filename is not a valid module name."""
    spec = importlib.util.spec_from_file_location("generate_integration_matrix", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


matrix = _load()


def _run(*arguments):
    """Run the generator from the repository root and return the parsed matrix."""
    completed = subprocess.run(
        [sys.executable, SCRIPT, *arguments],
        cwd=REPOSITORY_ROOT,
        capture_output=True,
        text=True,
        check=True)
    return json.loads(completed.stdout)["include"]


def _databases_of(include):
    return {entry["database"] for entry in include}


class for_selected_databases(unittest.TestCase):
    """The backend selection rules, isolated from the file system walk."""

    @staticmethod
    def _args(all_providers=False, databases=None):
        return argparse.Namespace(all_providers=all_providers, databases=databases)

    def test_pull_requests_cover_more_than_mongodb(self):
        # A pull request covering only MongoDB is what let MongoDB-shaped
        # assumptions merge green and break the nightly.
        self.assertIn("mongodb", matrix.PULL_REQUEST_DATABASES)
        self.assertGreater(len(matrix.PULL_REQUEST_DATABASES), 1)

    def test_defaults_to_the_pull_request_databases(self):
        self.assertEqual(
            matrix.PULL_REQUEST_DATABASES,
            matrix.selected_databases(self._args()))

    def test_all_providers_covers_every_backend(self):
        self.assertEqual(
            matrix.ALL_DATABASES,
            matrix.selected_databases(self._args(all_providers=True)))

    def test_all_providers_wins_over_an_explicit_set(self):
        self.assertEqual(
            matrix.ALL_DATABASES,
            matrix.selected_databases(self._args(all_providers=True, databases=("sqlite",))))

    def test_an_explicit_set_is_honored(self):
        self.assertEqual(
            ("sqlite",),
            matrix.selected_databases(self._args(databases=("sqlite",))))

    def test_every_pull_request_database_is_a_known_backend(self):
        for database in matrix.PULL_REQUEST_DATABASES:
            self.assertIn(database, matrix.ALL_DATABASES)


class for_parsing_databases(unittest.TestCase):
    """The --databases option, which must never silently select nothing."""

    def test_parses_a_comma_separated_list(self):
        self.assertEqual(("mongodb", "sqlite"), matrix._databases("mongodb, sqlite"))

    def test_rejects_an_unknown_backend(self):
        with self.assertRaises(argparse.ArgumentTypeError):
            matrix._databases("mongodb,mysql")

    def test_rejects_an_empty_selection(self):
        with self.assertRaises(argparse.ArgumentTypeError):
            matrix._databases(" , ")


class for_inherited_storage_specs(unittest.TestCase):
    def test_counts_the_shared_contract_facts(self):
        text = (
            "using Contract = Cratis.Chronicle.Storage.Alerts.for_IAlertIncidentsStorage.when_applying;\n"
            "public class and_competing_inserts_arrive : Contract.and_competing_inserts_arrive<Harness> {}"
        )
        self.assertEqual(1, matrix._inherited_fact_count(text))

    def test_includes_the_sql_server_parity_family_in_executed_filters(self):
        include = _run("--all-providers")
        parity = [entry for entry in include if "for_SqlServerAlertIncidentsStorage" in entry["filter"]]
        self.assertTrue(parity)
        self.assertEqual({"mssql"}, _databases_of(parity))
        self.assertEqual(1, len(parity))
        self.assertTrue(all("and_competing_inserts_arrive" in entry["filter"] for entry in parity))


class for_classes_no_job_would_run(unittest.TestCase):
    """A class that matches no filter never runs, and a green run does not show it."""

    @staticmethod
    def _write_classes(root, namespace, attribute):
        os.makedirs(os.path.join(root, namespace))
        for name, test in (("counted", "[Fact]"), ("other", attribute)):
            with open(os.path.join(root, namespace, f"{name}.cs"), "w", encoding="utf-8") as file:
                file.write(f"namespace Specs.{namespace};\n\npublic class {name}\n{{\n    {test}\n    public void should_run() {{ }}\n}}\n")

    def _check(self, attribute):
        with tempfile.TemporaryDirectory() as root:
            self._write_classes(root, "for_Things", attribute)
            # What a sharded namespace gets: only the class with a counted fact.
            return matrix.check_nothing_is_left_out({"for_Things": [("1of1", "FullyQualifiedName~Specs.for_Things.counted.")]}, root)

    def test_a_class_that_is_not_counted_fails_the_run_by_name(self):
        for attribute in ("[Theory]", "[OldKernelFact]", '[Fact(DisplayName = "Named")]',
                          '[Fact(SkipUnless = nameof(UsesMongoDB), Skip = "Requires MongoDB.")]',
                          '[Fact(Skip = "Requires [MongoDB].",\n        SkipUnless = nameof(UsesMongoDB))]'):
            with self.subTest(attribute=attribute), self.assertRaisesRegex(ValueError, r"Specs\.for_Things\.other"):
                self._check(attribute)

    def test_an_always_skipped_class_is_listed(self):
        self.assertEqual(["Specs.for_Things.other: every test is always skipped"], self._check('[Fact(Skip = "Does not work")]'))

    def test_the_run_lists_the_always_skipped_client_specs(self):
        with tempfile.TemporaryDirectory() as root:
            # A sharded namespace, since a plain namespace filter also selects its skipped classes.
            self._write_classes(os.path.join(root, matrix.CLIENT_ROOT), "for_Reactors", '[Fact(Skip = "Does not work")]')
            completed = subprocess.run(
                [sys.executable, SCRIPT, "--namespaces", "for_Reactors"], cwd=root, capture_output=True, text=True, check=True)
        self.assertIn("Not in the matrix: Specs.for_Reactors.other: every test is always skipped", completed.stderr)


class for_generating_the_matrix(unittest.TestCase):
    """The generated matrix, against the repository's real integration namespaces."""

    def test_container_startup_runs_only_in_the_fast_unit_lane(self):
        for arguments in ((), ("--all-providers",)):
            include = _run(*arguments)
            self.assertFalse(any(entry["namespace"].endswith(".for_ContainerStartup") for entry in include))

    def test_a_pull_request_run_covers_the_pull_request_databases(self):
        self.assertEqual(set(matrix.PULL_REQUEST_DATABASES), _databases_of(_run()))

    def test_a_scheduled_run_covers_every_backend(self):
        self.assertEqual(set(matrix.ALL_DATABASES), _databases_of(_run("--all-providers")))

    def test_the_shards_are_the_same_whatever_the_backends(self):
        # Backend selection must not change ownership of configurable-runtime shards.
        # The direct SQL Server contract family exists only in its provider lane (specified above).
        def shards(include):
            return {
                (entry["namespace"], entry["shard"], entry["filter"])
                for entry in include
                if entry["namespace"] not in {
                    "Cratis.Chronicle.Integration.SqlServerAlertIncidents",
                    "Cratis.Chronicle.Integration.for_OccurrenceProcessRecovery",
                }
            }

        self.assertEqual(shards(_run()), shards(_run("--all-providers")))

    def test_every_entry_carries_the_fields_the_workflow_reads(self):
        for entry in _run():
            self.assertEqual(
                {"namespace", "shard", "filter", "members", "mode", "database", "needs-docker"},
                set(entry) - {"neo4j-image", "neo4j-database-mode"})

    def test_per_process_activation_runs_only_out_of_process_with_mongodb(self):
        for arguments in ((), ("--all-providers",)):
            entries = [entry for entry in _run(*arguments)
                       if "for_PerProcessActivation" in entry["filter"]]
            self.assertTrue(entries)
            for entry in entries:
                self.assertEqual("outofprocess", entry["mode"])
                self.assertEqual("mongodb", entry["database"])

    def test_external_service_sinks_run_only_in_process_with_mongodb_so_no_lane_executes_zero_tests(self):
        for arguments in ((), ("--all-providers",), ("--databases", "sqlite")):
            entries = [entry for entry in _run(*arguments)
                       if entry["namespace"].endswith(".for_ExternalServiceSinks")]
            self.assertEqual([] if arguments == ("--databases", "sqlite") else [("inprocess", "mongodb")],
                             [(entry["mode"], entry["database"]) for entry in entries])

    def test_process_recovery_runs_only_out_of_process_with_postgresql(self):
        entries = [entry for entry in _run()
                   if "for_OccurrenceProcessRecovery" in entry["filter"]]
        self.assertEqual([], entries)
        for arguments in (("--all-providers",), ("--databases", "postgresql")):
            entries = [entry for entry in _run(*arguments)
                       if "for_OccurrenceProcessRecovery" in entry["filter"]]
            self.assertTrue(entries)
            for entry in entries:
                self.assertEqual("outofprocess", entry["mode"])
                self.assertEqual("postgresql", entry["database"])

    def test_graph_projections_run_in_process_and_on_each_other_backend_out_of_process(self):
        def lanes(*arguments):
            return {(entry["mode"], entry["database"]) for entry in _run(*arguments)
                    if entry["namespace"].endswith(".GraphProjections")}

        self.assertEqual({("inprocess", "mongodb"), ("outofprocess", "sqlite")}, lanes())
        self.assertEqual(
            {("inprocess", "mongodb"), ("outofprocess", "sqlite"), ("outofprocess", "postgresql"), ("outofprocess", "mssql")},
            lanes("--all-providers"))

    def test_graph_projections_run_one_extra_lane_on_neo4j_enterprise_with_a_database_per_namespace(self):
        for arguments in ((), ("--all-providers",)):
            graph = [entry for entry in _run(*arguments) if entry["namespace"].endswith(".GraphProjections")]
            enterprise = [entry for entry in graph if "neo4j-image" in entry]
            self.assertEqual(1, len(enterprise))
            self.assertEqual("neo4j:5-enterprise", enterprise[0]["neo4j-image"])
            self.assertEqual("PerNamespace", enterprise[0]["neo4j-database-mode"])
            self.assertEqual(("inprocess", "mongodb"), (enterprise[0]["mode"], enterprise[0]["database"]))
            self.assertTrue(enterprise[0]["needs-docker"])
            # Every other lane stays on the Community edition in single database mode.
            self.assertEqual(len(graph) - 1, len([entry for entry in graph if "neo4j-database-mode" not in entry]))

    def test_an_unknown_backend_fails_the_run(self):
        completed = subprocess.run(
            [sys.executable, SCRIPT, "--databases", "mysql"],
            cwd=REPOSITORY_ROOT,
            capture_output=True,
            text=True,
            check=False)
        self.assertNotEqual(0, completed.returncode)



def _directories(root):
    return sorted(entry for entry in os.listdir(os.path.join(REPOSITORY_ROOT, root))
                  if os.path.isdir(os.path.join(REPOSITORY_ROOT, root, entry)) and entry not in ("bin", "obj"))


def _build(suite, batches=None):
    """Generate in-process, so a spec can swap the batch table without touching the generator's own."""
    return matrix.build_include(suite, matrix.PULL_REQUEST_DATABASES, matrix.BATCHES if batches is None else batches)


def _members(entry):
    return [member for member in entry["members"].split(",") if member]


class for_batched_namespaces(unittest.TestCase):
    """Short namespaces share a job; nothing may be dropped, duplicated or silently joined."""

    CONFIG_RESTRICTED = (
        "SqlServerAlertIncidents", "for_KernelTlsLifecycle", "for_PerProcessActivation",
        "for_OccurrenceProcessRecovery", "for_ContainerStartup", "for_ExternalServiceSinks",
    )

    def test_the_kernel_and_clustering_suites_cover_every_directory_exactly_once(self):
        for suite, root in (("kernel", "Integration/Kernel"), ("clustering", "Integration/Clustering")):
            with self.subTest(suite=suite):
                prefix = matrix.SUITES[suite]["prefix"]
                covered = []
                for entry in _run("--suite", suite):
                    covered += _members(entry) or [entry["namespace"]]
                self.assertEqual(sorted(prefix + name for name in _directories(root)), sorted(covered))

    def test_the_kernel_and_clustering_suites_have_the_expected_job_counts(self):
        # The new for_Observer namespace stays solo, alongside Occurrences and Statistics. So does for_DormantObserver:
        # it waits minutes for observers to be released, which is longer than any batch may take. And so does
        # for_UnseenObserverRemoval: its three kernels start one after the other, and it waits out periods of its own.
        # for_PatternCapture and EventTypeResolution are new and unmeasured, so each runs alone until hosted
        # timings justify a batch (a new namespace never joins a batch silently). NamespaceFencing is new as well and
        # runs alone for the same reason, and so does Branches (rehearsals and branches).
        self.assertEqual(12, len(_run("--suite", "kernel")))
        # The shared batch, for_Occurrences and eight namespaces, each alone until timed. Seven were added
        # with the all-in-on-Orleans program (client observer serving, client registration, event type registry,
        # many client observers, multiplexed observation, observer definition registry, silo supervisor);
        # the eighth is for_OwnerlessPartitionReplay.
        self.assertEqual(10, len(_run("--suite", "clustering")))

    def test_kernel_and_clustering_filters_end_with_a_dot_so_a_namespace_is_not_a_prefix(self):
        for suite in ("kernel", "clustering"):
            for entry in _run("--suite", suite):
                for part in entry["filter"].split("|"):
                    self.assertRegex(part, r"^FullyQualifiedName~[\w.]+\.$")

    def test_batch_members_exist_are_disjoint_and_are_not_sharded_or_config_restricted(self):
        seen = set()
        for suite, batches in matrix.BATCHES.items():
            root = matrix.SUITES[suite]["root"]
            for batch in batches:
                self.assertGreater(len(batch), 1)
                for name in batch:
                    with self.subTest(suite=suite, member=name):
                        self.assertTrue(os.path.isdir(os.path.join(REPOSITORY_ROOT, root, name)))
                        self.assertNotIn((suite, name), seen)
                        seen.add((suite, name))
                        if suite == "client":
                            self.assertNotIn(name, matrix.SHARD_COUNTS)
                            self.assertNotIn(name, self.CONFIG_RESTRICTED)

    def test_every_client_batch_member_has_a_plain_namespace_filter(self):
        # The parity-wrapper union path is not a plain namespace filter, so a member there cannot be batched.
        for entry in _run():
            if entry["members"]:
                for member in _members(entry):
                    self.assertIn(f"FullyQualifiedName~{member}", entry["filter"].split("|"))

    def test_the_filters_in_a_batched_run_equal_the_filters_of_the_unbatched_run(self):
        for suite in ("client", "kernel", "clustering"):
            with self.subTest(suite=suite):
                solo = _build(suite, {})
                batched = _build(suite)
                configs = {(e.get("mode"), e.get("database")) for e in solo}
                self.assertEqual(configs, {(e.get("mode"), e.get("database")) for e in batched})
                for config in configs:
                    def union(include):
                        return {part for e in include if (e.get("mode"), e.get("database")) == config
                                for part in e["filter"].split("|")}
                    self.assertEqual(union(solo), union(batched))

    def test_every_entry_has_members_and_labels_are_unique_per_configuration(self):
        for suite in ("client", "kernel", "clustering"):
            include = _run("--suite", suite)
            labels = set()
            for entry in include:
                self.assertIn("members", entry)
                label = (entry["namespace"], entry["shard"], entry.get("mode"), entry.get("database"))
                self.assertNotIn(label, labels)
                labels.add(label)
                if entry["members"]:
                    self.assertEqual(
                        matrix.SUITES[suite]["prefix"] + "+".join(m[len(matrix.SUITES[suite]["prefix"]):] for m in _members(entry)),
                        entry["namespace"])
                    self.assertEqual("all", entry["shard"])

    def test_batching_removes_twelve_client_jobs_from_a_pull_request_run(self):
        self.assertEqual(len(_build("client", {})) - 12, len(_build("client")))

    def test_a_namespace_in_a_batch_that_is_sharded_is_rejected(self):
        with self.assertRaises(ValueError):
            _build("client", {"client": [["Projections", "for_Reactors"]]})

    def test_configuration_restricted_namespaces_cannot_be_batched(self):
        for name in self.CONFIG_RESTRICTED:
            with self.subTest(namespace=name), self.assertRaises(ValueError):
                _build("client", {"client": [[name, "for_PublicClientApis"]]})

    def test_special_cases_keep_their_solo_lanes_when_all_providers_run(self):
        include = _run("--all-providers")
        lanes = {
            "SqlServerAlertIncidents": ("outofprocess", "mssql"),
            "for_KernelTlsLifecycle": ("outofprocess", "mongodb"),
            "for_PerProcessActivation": ("outofprocess", "mongodb"),
            "for_OccurrenceProcessRecovery": ("outofprocess", "postgresql"),
            "for_ExternalServiceSinks": ("inprocess", "mongodb"),
        }
        for name, lane in lanes.items():
            with self.subTest(namespace=name):
                entries = [entry for entry in include if entry["namespace"] == matrix.NAMESPACE_PREFIX + name]
                self.assertEqual(1, len(entries))
                self.assertEqual(lane, (entries[0]["mode"], entries[0]["database"]))
                self.assertEqual("", entries[0]["members"])
                self.assertEqual(matrix._shards_for(name)[0][1], entries[0]["filter"])



class for_a_namespace_selection(unittest.TestCase):
    """A pull request that maps to some namespaces runs only those, with nothing else about them changed."""

    def _failing(self, *arguments):
        return subprocess.run([sys.executable, SCRIPT, *arguments], cwd=REPOSITORY_ROOT,
                              capture_output=True, text=True, check=False)

    def test_selected_namespaces_keep_the_same_shards_and_configurations_as_the_full_matrix(self):
        wanted = {"Cratis.Chronicle.Integration.for_Reducers", "Cratis.Chronicle.Integration.Projections"}
        selected = _run("--namespaces", "for_Reducers,Projections")
        self.assertEqual(wanted, {entry["namespace"] for entry in selected})
        for entry in _run():
            if entry["namespace"] in wanted:
                self.assertIn(entry, selected)

    def test_a_selected_namespace_does_not_pull_in_the_namespaces_it_is_batched_with(self):
        batched = matrix.BATCHES["client"][0]
        alone = _run("--namespaces", batched[0])
        self.assertEqual([matrix.NAMESPACE_PREFIX + batched[0]], sorted({entry["namespace"] for entry in alone}))
        self.assertTrue(all(entry["members"] == "" for entry in alone))

    def test_two_selected_batch_partners_still_share_their_job(self):
        batched = matrix.BATCHES["client"][0]
        together = _run("--namespaces", ",".join(batched[:2]))
        self.assertTrue(together)
        self.assertTrue(all(entry["members"] for entry in together))

    def test_an_empty_selection_is_an_empty_matrix_not_the_whole_one(self):
        self.assertEqual([], _run("--namespaces", ""))

    def test_an_unknown_namespace_fails_the_run_instead_of_quietly_running_nothing(self):
        completed = self._failing("--namespaces", "for_Reducers,for_Typo")
        self.assertNotEqual(0, completed.returncode)
        self.assertIn("for_Typo", completed.stderr)


class for_sharded_namespaces(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.namespaces = {}
        for namespace, count in matrix.SHARD_COUNTS.items():
            groups = matrix._group_by_ancestor(
                matrix._test_class_counts(os.path.join(matrix.CLIENT_ROOT, namespace)))
            shards = matrix._shards_for(namespace)
            terms = [test_filter.split("|") for _, test_filter in shards]
            cls.namespaces[namespace] = (count, groups, shards, terms)

    def test_the_slowest_split_namespaces_have_the_measured_shard_counts(self):
        self.assertEqual({"for_EventSequence": 5, "Projections": 5, "for_Imports": 2},
                         {name: matrix.SHARD_COUNTS[name] for name in ("for_EventSequence", "Projections", "for_Imports")})

    def test_the_two_slowest_solo_namespaces_have_two_shards_with_no_empty_shard(self):
        for namespace in ("for_ReadModels", "for_EventStoreSubscriptions"):
            with self.subTest(namespace=namespace):
                self.assertEqual(2, matrix.SHARD_COUNTS[namespace])
                _, _, shards, terms = self.namespaces[namespace]
                self.assertEqual(["1of2", "2of2"], [label for label, _ in shards])
                self.assertTrue(all(terms))

    def test_labels_cover_every_configured_shard(self):
        for namespace, (count, _, shards, _) in self.namespaces.items():
            with self.subTest(namespace=namespace):
                self.assertEqual([f"{index}of{count}" for index in range(1, count + 1)],
                                 [label for label, _ in shards])

    def test_shards_cover_every_group_exactly_once(self):
        for namespace, (_, groups, _, terms) in self.namespaces.items():
            with self.subTest(namespace=namespace):
                expected = {f"FullyQualifiedName~{name}." for name in groups}
                self.assertEqual(expected, set().union(*terms))
                self.assertEqual(len(expected), sum(len(shard) for shard in terms))

    def test_no_filter_owns_a_subtree_in_another_shard(self):
        for namespace, (_, _, _, terms) in self.namespaces.items():
            ownership = [(term, index) for index, shard in enumerate(terms) for term in shard]
            with self.subTest(namespace=namespace):
                self.assertFalse(any(other.startswith(term) for term, owner in ownership
                                     for other, sibling in ownership if owner != sibling))

    def test_fact_counts_are_conserved_and_balanced(self):
        for namespace, (_, groups, _, terms) in self.namespaces.items():
            counts = {f"FullyQualifiedName~{name}.": facts for name, facts in groups.items()}
            loads = [sum(counts[term] for term in shard) for shard in terms]
            with self.subTest(namespace=namespace, loads=loads):
                total_facts = sum(matrix._test_class_counts(os.path.join(matrix.CLIENT_ROOT, namespace)).values())
                self.assertEqual(total_facts, sum(loads))
                self.assertLessEqual(max(loads), 1.5 * median(loads))

    def test_event_sequence_keeps_the_old_two_shard_filter_union(self):
        _, groups, _, terms = self.namespaces["for_EventSequence"]
        old_terms = {f"FullyQualifiedName~{name}." for bucket in matrix._pack(groups, 2) for name in bucket}
        self.assertEqual(old_terms, set().union(*terms))


class for_the_client_start_order(unittest.TestCase):
    """GitHub starts matrix jobs in include order, so the slowest shards must come first (#5875)."""

    @staticmethod
    def _client(*arguments):
        return _run(*arguments)

    @staticmethod
    def _key(entry):
        return json.dumps(entry, sort_keys=True)

    def test_the_ordering_never_changes_the_set_of_entries(self):
        ordered = matrix.build_include("client", matrix.ALL_DATABASES, matrix.BATCHES)
        original = matrix.order_longest_first(ordered, {})
        self.assertEqual(sorted(map(self._key, original)), sorted(map(self._key, ordered)))
        self.assertEqual(len(ordered), len(set(map(self._key, ordered))))

    def test_an_empty_table_keeps_the_original_order(self):
        entries = [{"namespace": f"Cratis.Chronicle.Integration.{name}", "shard": "all"} for name in ("b", "a", "c")]
        self.assertEqual(entries, matrix.order_longest_first(entries, {}))

    def test_listed_entries_come_longest_first_and_unlisted_ones_follow_in_order(self):
        prefix = matrix.NAMESPACE_PREFIX
        entries = [{"namespace": prefix + name, "shard": shard} for name, shard in
                   (("x", "all"), ("fast", "all"), ("y", "all"), ("slow", "1of2"), ("fast", "all"))]
        ordered = matrix.order_longest_first(entries, {"slow|1of2": 900, "fast|all": 100})
        self.assertEqual(["slow", "fast", "fast", "x", "y"], [e["namespace"][len(prefix):] for e in ordered])

    def test_a_batch_is_ordered_by_its_first_member(self):
        prefix = matrix.NAMESPACE_PREFIX
        entries = [{"namespace": prefix + "a", "shard": "all"}, {"namespace": prefix + "b+c", "shard": "all"}]
        ordered = matrix.order_longest_first(entries, {"b|all": 50})
        self.assertEqual(prefix + "b+c", ordered[0]["namespace"])

    def test_the_generated_client_matrix_starts_listed_shards_longest_first(self):
        seconds = matrix._load_shard_seconds()
        include = self._client("--all-providers")
        durations = [seconds.get(f"{e['namespace'].removeprefix(matrix.NAMESPACE_PREFIX).split('+')[0]}|{e['shard']}", 0)
                     for e in include]
        self.assertEqual(sorted(durations, reverse=True), durations)
        self.assertGreater(durations[0], 0)

    def test_every_shard_the_table_names_is_a_shard_the_generator_emits(self):
        seconds = matrix._load_shard_seconds()
        emitted = {f"{e['namespace'].removeprefix(matrix.NAMESPACE_PREFIX)}|{e['shard']}"
                   for e in self._client("--all-providers")}
        self.assertEqual([], sorted(set(seconds) - emitted))

    def test_every_client_configuration_is_still_generated_with_the_split(self):
        # The split changes shards, never the configurations a namespace runs in.
        include = self._client("--all-providers")
        for namespace in ("for_ReadModels", "for_EventStoreSubscriptions"):
            with self.subTest(namespace=namespace):
                entries = [e for e in include if e["namespace"].endswith("." + namespace)]
                self.assertEqual(2 * len(matrix.INFRA_CONFIGS), len(entries))

    def test_other_suites_keep_their_declared_order(self):
        for suite in ("kernel", "clustering"):
            with self.subTest(suite=suite):
                names = [e["namespace"] for e in self._client("--suite", suite)]
                declared = [unit[0] for unit in matrix._suite_units(suite, matrix.BATCHES)]
                self.assertEqual(declared, names)


if __name__ == "__main__":
    unittest.main()
