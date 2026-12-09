"""ADR-0057 Lane O runner. Runs the fixed order declared in PROTOCOL.md and keeps every raw output.

Usage: python run.py --dotnet <dotnet.exe> --engine <clean Engine checkout> --bin <dir with LaneO.dll> --out <new dir>
                     --attempt <1|2> [--smoke [--layers l1,l2,l3]]
An observation always runs every layer in one invocation. --smoke shortens every phase and runs one round or pair;
smoke output is preparation, never an observation. Nothing this runner writes is a qualifying result.
"""
from hashlib import sha256
from pathlib import Path
import argparse
import sys
import json
import os
import statistics
import subprocess
import threading
import time

SERVER_MASK, LOAD_MASK, CONTROL_MASK = "3F", "FC0", "FF000"
L1_MASK = "4"
RATES = (1000, 2000)
CONNECTIONS, MAX_OUTSTANDING, TIMEOUT_SECONDS = 64, 4096, 5
WARMUP_SECONDS, MEASURE_SECONDS, PAIRS, L1_ROUNDS = 60, 180, 5, 5
ENGINE_HEAD = "66aa6bf2da4fd8fc9f0693b8bc932681dc2438d9"
SDK_VERSION, RUNTIME = "11.0.100", ".NET 11.0.0"
SOURCES = ("PROTOCOL.md", "Program.cs", "LaneO.csproj", "packages.lock.json", "run.py", "build-windows.ps1")
LABEL = ("Non-qualifying local observation under ADR-0057 Lane O (PROTOCOL.md, 2026-12-09). "
         "This host is not a reference host; no value here clears a budget, #18 item 3, #3 or any production gate.")
FIELDS = {"l2": 1, "l3": 2}
LAYER = {"l2": "http", "l3": "graphql"}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--dotnet", required=True, type=Path)
    parser.add_argument("--engine", required=True, type=Path)
    parser.add_argument("--bin", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--attempt", type=int, choices=(1, 2))
    parser.add_argument("--layers", default="l1,l2,l3")
    parser.add_argument("--smoke", action="store_true")
    args = parser.parse_args()
    layers = args.layers.split(",")
    if not args.smoke and (layers != ["l1", "l2", "l3"] or args.attempt is None):
        raise SystemExit("An observation runs l1,l2,l3 in one invocation and names its --attempt (PROTOCOL.md).")
    inherited = sorted(name for name in os.environ if name.upper().startswith(("DOTNET_", "COMPLUS_", "CORECLR_")))
    if inherited:
        raise SystemExit(f"Unset runtime variables before running: {inherited}")
    args.out.mkdir(parents=True, exist_ok=False)
    set_affinity(CONTROL_MASK)
    here = Path(__file__).resolve().parent
    binaries = hash_tree(args.bin)
    manifest = {
        "label": LABEL, "qualifying": False, "smoke": args.smoke, "attempt": args.attempt, "argv": sys.argv,
        "engineHead": git(args.engine, "rev-parse", "HEAD"), "engineDirty": git(args.engine, "status", "--porcelain") != "",
        "sdkVersion": subprocess.run([str(args.dotnet), "--version"], capture_output=True, text=True).stdout.strip(),
        "sources": {name: sha256((here / name).read_bytes()).hexdigest() for name in SOURCES},
        "binaries": binaries,
    }
    write(args.out / "manifest.json", manifest)
    if manifest["engineHead"] != ENGINE_HEAD or manifest["engineDirty"] or manifest["sdkVersion"] != SDK_VERSION:
        raise SystemExit("Engine head, cleanliness or SDK version does not match PROTOCOL.md; see manifest.json")
    run = Runner(args.dotnet.resolve(), (args.bin / "LaneO.dll").resolve(), args.out, args.smoke)
    summary = {"label": LABEL, "qualifying": False, "smoke": args.smoke, "attempt": args.attempt, "argv": sys.argv,
               "started": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()), "outcome": "incomplete"}
    try:
        if "l1" in layers:
            summary["l1"] = run.l1()
        for layer in ("l2", "l3"):
            if layer in layers:
                summary[layer] = run.endpoint(layer)
        summary["outcome"] = "valid"
    except SystemExit as stop:
        summary["outcome"] = "invalid"
        summary["failure"] = str(stop.code)
        raise
    except BaseException as error:
        summary["outcome"] = "error"
        summary["failure"] = f"{type(error).__name__}: {error}"
        raise
    finally:
        changed = sorted(name for name, digest in hash_tree(args.bin).items() if binaries.get(name) != digest)
        summary["binariesChanged"] = changed
        if changed:
            summary["outcome"] = "invalid"
            summary["failure"] = "An input binary changed during the fixed run"
        summary["finished"] = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
        write(args.out / "summary.json", summary)
    if changed:
        raise SystemExit("An input binary changed during the fixed run")


class Runner:
    def __init__(self, dotnet, dll, out, smoke):
        self.dotnet, self.dll, self.out, self.smoke = dotnet, dll, out, smoke

    def env(self, mask, tiered):
        environment = dict(os.environ, DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1", LANE_O_AFFINITY=mask)
        if not tiered:
            environment["DOTNET_TieredCompilation"] = "0"
        return environment

    # ------------------------------------------------------------ L1
    def l1(self):
        rounds = 1 if self.smoke else L1_ROUNDS
        size = "smoke" if self.smoke else "full"
        samples = []
        for number in range(1, rounds + 1):
            order = ("off", "callback", "on") if number % 2 == 1 else ("on", "callback", "off")
            results = {}
            for arm in order:
                stem = self.out / f"l1-{number:02}-{arm}"
                process = spawn(L1_MASK, [str(self.dotnet), str(self.dll), "l1", arm, size],
                                env=self.env(L1_MASK, tiered=False), stdout=subprocess.PIPE, stderr=subprocess.PIPE)
                try:
                    stdout, stderr = process.communicate(timeout=600)
                except subprocess.TimeoutExpired:
                    process.kill()
                    stdout, stderr = process.communicate()
                    stem.with_suffix(".json").write_bytes(stdout)
                    stem.with_suffix(".stderr").write_bytes(stderr)
                    raise SystemExit(f"L1 {arm} round {number} timed out; raw output kept at {stem}")
                stem.with_suffix(".json").write_bytes(stdout)
                stem.with_suffix(".stderr").write_bytes(stderr)
                parsed = json.loads(stdout)
                if process.returncode != 0 or not parsed["valid"] or parsed["arm"] != arm:
                    raise SystemExit(f"L1 {arm} round {number} invalid; raw output kept at {stem}")
                results[arm] = parsed
            samples.append({"round": number, "order": order, "results": results})
        per_arm = {arm: [per_dispatch(sample["results"][arm]) for sample in samples] for arm in ("off", "callback", "on")}
        deltas = {}
        for name, left, right in (("on_minus_off", "on", "off"), ("callback_minus_off", "callback", "off")):
            pairs = list(zip(per_arm[left], per_arm[right], strict=True))
            deltas[name] = {
                "nanoseconds": describe([a["nanoseconds"] - b["nanoseconds"] for a, b in pairs]),
                "bytes": describe([a["bytes"] - b["bytes"] for a, b in pairs]),
                "gen0PerMillion": describe([a["gen0PerMillion"] - b["gen0PerMillion"] for a, b in pairs]),
            }
        return {"rounds": rounds, "perArm": {arm: {"nanoseconds": describe([v["nanoseconds"] for v in values]),
                                                    "bytes": describe([v["bytes"] for v in values]),
                                                    "cv": cv([v["nanoseconds"] for v in values])}
                                              for arm, values in per_arm.items()},
                "deltas": deltas,
                "unstable": any(cv([v["nanoseconds"] for v in values]) > 0.15 for values in per_arm.values())}

    # ------------------------------------------------------------ L2 and L3
    def endpoint(self, layer):
        pairs = 1 if self.smoke else PAIRS
        warmup, measure = (5, 10) if self.smoke else (WARMUP_SECONDS, MEASURE_SECONDS)
        report = {}
        for rate in RATES:
            observed = {"off": [], "on": []}
            for number in range(1, pairs + 1):
                order = ("off", "on") if number % 2 == 1 else ("on", "off")
                for arm in order:
                    observed[arm].append(self.arm(layer, arm, rate, number, warmup, measure))
            fields = FIELDS[layer]
            def metric(name):
                return {arm: [row[name] for row in rows] for arm, rows in observed.items()}
            entry = {"pairs": pairs, "fieldsPerRequest": fields, "perArm": {}, "deltas": {}}
            for name in ("p50Microseconds", "p95Microseconds", "p99Microseconds", "completedThroughput",
                         "cpuMicrosecondsPerRequest", "allocatedBytesPerRequest", "gen0", "gen1", "gen2",
                         "schedulerMaxLagMicroseconds", "loadCpuMilliseconds"):
                values = metric(name)
                entry["perArm"][name] = {arm: {**describe(v), "cv": cv(v)} for arm, v in values.items()}
                differences = [on - off for on, off in zip(values["on"], values["off"], strict=True)]
                entry["deltas"][name] = describe(differences)
                if name in ("p99Microseconds", "completedThroughput"):
                    entry["deltas"][name + "Percent"] = describe(
                        [100.0 * (on - off) / off for on, off in zip(values["on"], values["off"], strict=True)])
            for name in ("cpuMicrosecondsPerRequest", "allocatedBytesPerRequest"):
                entry["perField"] = entry.get("perField", {})
                entry["perField"][name.replace("Request", "Field")] = describe(
                    [(on - off) / fields for on, off in zip(metric(name)["on"], metric(name)["off"], strict=True)])
            entry["unstable"] = any(entry["perArm"][name][arm]["cv"] > 0.15
                                    for name in ("p99Microseconds", "completedThroughput") for arm in ("off", "on"))
            entry["throughputNote"] = ("Open-loop at a fixed sub-saturation rate: completed throughput is bounded by "
                                       "construction to about 0.973-1.0 of the offered rate in any valid run, so it is "
                                       "not informative and cannot test the throughput budget.")
            report[str(rate)] = entry
        return report

    def arm(self, layer, arm, rate, number, warmup, measure):
        stem = self.out / f"{layer}-{rate}-{number:02}-{arm}"
        server = spawn(SERVER_MASK, [str(self.dotnet), str(self.dll), "server", LAYER[layer], arm],
                                  env=self.env(SERVER_MASK, tiered=True), stdin=subprocess.PIPE,
                                  stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, encoding="utf-8")
        server_lines, load_lines = [], []
        server_errors = Drain(server.stderr)
        try:
            ready = json.loads(read_line(server, server_lines))
            expected_propagator = "LocalRootIngressPropagator"
            if (not ready.get("ready") or ready["layer"] != LAYER[layer] or ready["arm"] != arm
                    or (ready["propagator"] == expected_propagator) != (arm == "on")):
                raise SystemExit(f"Server started with the wrong layer, arm or propagator {ready}; raw output kept at {stem}")
            load = spawn(LOAD_MASK, [str(self.dotnet), str(self.dll), "load", LAYER[layer], ready["url"], ready["thumbprint"],
                                     str(rate), str(warmup), str(measure), str(CONNECTIONS), str(MAX_OUTSTANDING),
                                     str(TIMEOUT_SECONDS)],
                                    env=self.env(LOAD_MASK, tiered=True), stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                    text=True, encoding="utf-8")
            load_errors = Drain(load.stderr)
            marks = []
            watchdog = threading.Timer(warmup + measure + 120, load.kill)
            watchdog.start()
            try:
                for line in load.stdout:
                    load_lines.append(line)
                    if line.strip() in ("MEASURE_START", "MEASURE_END"):
                        server.stdin.write("mark\n")
                        server.stdin.flush()
                        marks.append(json.loads(read_line(server, server_lines)))
                load.wait(timeout=60)
            finally:
                watchdog.cancel()
            if load.returncode not in (0, 3):
                raise SystemExit(f"Load exited {load.returncode} (killed by the watchdog if negative or 1); "
                                 f"raw output kept at {stem}")
            server.stdin.write("stop\n")
            server.stdin.flush()
            stop = json.loads(read_line(server, server_lines))
            server.wait(timeout=60)
        finally:
            if "load" in locals() and load.poll() is None:
                load.kill()
            if server.poll() is None:
                server.kill()
            stem.with_suffix(".server.jsonl").write_text("".join(server_lines), encoding="utf-8")
            stem.with_suffix(".load.jsonl").write_text("".join(load_lines), encoding="utf-8")
            stem.with_suffix(".server.stderr").write_text(server_errors.text(), encoding="utf-8")
            if "load_errors" in locals():
                stem.with_suffix(".load.stderr").write_text(load_errors.text(), encoding="utf-8")
        try:
            result = json.loads(load_lines[-1])
        except (IndexError, json.JSONDecodeError):
            raise SystemExit(f"{layer} {arm} rate {rate} pair {number} produced no result; raw output kept at {stem}")
        if len(marks) != 2 or load.returncode != 0 or not result["valid"]:
            raise SystemExit(f"{layer} {arm} rate {rate} pair {number} invalid; raw output kept at {stem}")
        offered, measured, fields = result["offered"], result["measured"], FIELDS[layer]
        primed = ready["primed"]  # one direct dispatch before serving publishes the histogram (Lane S finding)
        expected_dispatches = offered * fields + primed
        checks = {
            "handled": stop["handled"] == expected_dispatches,
            "rejected": stop["rejected"] == 0,
            "drops": stop["drops"] == 0,
            "completions": stop["completions"] == (expected_dispatches if arm == "on" else 0),
            "points": stop["points"] == (expected_dispatches if arm == "on" else 0),
            "invalidPoints": stop["invalidPoints"] == 0,
            # Runtime proof of the arm: every request handler ran inside one local-root hosting activity (On) or none (Off).
            "handledInActivity": stop["handledInActivity"] == (offered * fields if arm == "on" else 0),
            "hostingStarted": stop["hostingStarted"] == (offered if arm == "on" else 0),
            "remoteParent": stop["handledRemoteParent"] == 0 and stop["hostingRemoteParent"] == 0,
        }
        if not all(checks.values()):
            raise SystemExit(f"{layer} {arm} rate {rate} pair {number} failed completeness {checks}; raw output kept at {stem}")
        start, end = marks
        return {
            "p50Microseconds": result["p50Microseconds"], "p95Microseconds": result["p95Microseconds"],
            "p99Microseconds": result["p99Microseconds"], "completedThroughput": result["completedThroughput"],
            "cpuMicrosecondsPerRequest": 1000.0 * (end["cpuMilliseconds"] - start["cpuMilliseconds"]) / measured,
            "allocatedBytesPerRequest": (end["allocatedBytes"] - start["allocatedBytes"]) / measured,
            "schedulerMaxLagMicroseconds": result["schedulerMaxLagMicroseconds"],
            "loadCpuMilliseconds": result["loadCpuMilliseconds"],
            "gen0": end["gen0"] - start["gen0"], "gen1": end["gen1"] - start["gen1"], "gen2": end["gen2"] - start["gen2"],
        }


class Drain:
    def __init__(self, stream):
        self.parts = []
        self.thread = threading.Thread(target=lambda: self.parts.extend(stream), daemon=True)
        self.thread.start()

    def text(self):
        self.thread.join(timeout=5)
        return "".join(self.parts)


def hash_tree(root):
    return {str(file.relative_to(root)).replace("\\", "/"): sha256(file.read_bytes()).hexdigest()
            for file in sorted(root.rglob("*")) if file.is_file()}


def git(root, *arguments):
    return subprocess.run(["git", "-C", str(root), *arguments], capture_output=True, text=True, check=True).stdout.strip()


def set_affinity(mask):
    """Pin this controller. A child process inherits the mask at creation, so the runtime sizes itself to it."""
    import ctypes
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.GetCurrentProcess.restype = ctypes.c_void_p
    if not kernel.SetProcessAffinityMask(ctypes.c_void_p(kernel.GetCurrentProcess()), ctypes.c_size_t(int(mask, 16))):
        raise SystemExit(f"Could not set affinity {mask}: {ctypes.get_last_error()}")


def spawn(mask, argv, **options):
    set_affinity(mask)
    try:
        return subprocess.Popen(argv, **options)
    finally:
        set_affinity(CONTROL_MASK)


def read_line(process, sink):
    line = process.stdout.readline()
    if not line:
        raise SystemExit("Server closed its output early")
    sink.append(line)
    return line


def per_dispatch(observation):
    frequency = observation["frequency"]
    batches = observation["measured"]
    iterations = sum(batch["iterations"] for batch in batches)
    return {
        "nanoseconds": statistics.median(batch["ticks"] * 1e9 / frequency / batch["iterations"] for batch in batches),
        "bytes": sum(batch["allocated"] for batch in batches) / iterations,
        "gen0PerMillion": 1e6 * sum(batch["gen0"] for batch in batches) / iterations,
    }


def describe(values):
    return {"median": statistics.median(values), "min": min(values), "max": max(values), "values": values}


def cv(values):
    if len(values) < 2:
        return 0.0
    mean = statistics.fmean(values)
    return statistics.stdev(values) / mean if mean else 0.0


def write(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
