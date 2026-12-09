from pathlib import Path
from tempfile import TemporaryDirectory
import json
import subprocess
import sys

root = Path(__file__).resolve().parent
spec = json.loads((root / "check.json").read_text(encoding="utf-8"))
command = [sys.executable if item == "{python}" else item for item in spec["command"]]
result = subprocess.run([*command, "sample.json"], cwd=root, check=True, capture_output=True, text=True)
report = json.loads(result.stdout)
assert all(report[key] == value for key, value in spec["expected"].items()), report
invalid = subprocess.run([*command, "check.json"], cwd=root, capture_output=True, text=True)
assert invalid.returncode == 2 and invalid.stderr, "Malformed input was accepted"

def run_case(values, *, error=None):
    with TemporaryDirectory() as directory:
        path = Path(directory) / "case.json"
        path.write_text(json.dumps(values), encoding="utf-8")
        result = subprocess.run([*command, str(path)], cwd=root, capture_output=True, text=True, timeout=30)
    if error is not None:
        assert result.returncode == 2 and error in result.stderr, result
        return None
    assert result.returncode == 0, result
    return json.loads(result.stdout)

directory = subprocess.run([*command, "."], cwd=root, capture_output=True, text=True, timeout=30)
assert directory.returncode == 2 and directory.stderr and "Unhandled exception" not in directory.stderr, directory

from math import isclose
report = run_case({"vector": [1.5e308, 1.5e308], "direction": [1,1], "includeMetrics": True})
assert report["parallel"] == [1.5e308, 1.5e308] and report["perpendicular"] == [0,0], report
assert report["angleDegrees"] == 0 and report["componentDot"] == 0, report
case = run_case({"vector": [0,1], "direction": [1,0], "includeMetrics": True})
assert isclose(case["angleDegrees"], 90) and case["relativeOrthogonalityError"] == 0, case
case = run_case({"vector": [-4,0], "direction": [2,0], "includeMetrics": True})
assert isclose(case["angleDegrees"], 180), case
case = run_case({"vector": [0,0], "direction": [1,0], "includeMetrics": True})
assert case["angleDegrees"] is None, case

print("Sample, invalid input, and regression checks passed.")
