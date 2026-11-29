#!/usr/bin/env python3
"""PostToolUse(Edit|Write) habit hook for library code.

Sensors (strict analyzer build + a few text checks) report findings on the lines changed since
HEAD in the edited file. Findings are mapped to a smell and returned as coaching guidance, so the
cause gets fixed rather than the rule silenced. Guidance text lives in .claude/habits/guidance.json.
"""
import json
import os
import re
import subprocess
import sys

ROOT = os.environ.get("CLAUDE_PROJECT_DIR") or os.getcwd()
TEXT_SENSORS = [
    ("bare-catch", re.compile(r"\bcatch\s*(\(\s*(System\.)?Exception\b[^)]*\))?\s*(\{.*)?$")),
    ("current-time", re.compile(r"\bDateTime(Offset)?\.(Now|UtcNow|Today)\b")),
    ("debug-output", re.compile(r"\b(Console|Debug|Trace)\.(Write|WriteLine|Print)\b")),
    ("member-hiding", re.compile(r"\b(public|internal|protected|private)\s+new\s+[\w<>\[\],. ]+\s+(this\b|\w+\s*[({=;])")),
    ("suppression", re.compile(r"#pragma\s+warning\s+disable|SuppressMessage\s*\(")),
    ("public-surface", re.compile(r"^\s*(public|protected)\s+(?!override\b)[^;=]*[({]|^\s*(public|protected)\s+(?!override\b)[\w<>\[\],. ]+\s+\w+\s*(;|=|\{\s*get)")),
]


def run(args):
    return subprocess.run(args, cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, universal_newlines=True).stdout


def changed_lines(rel):
    tracked = subprocess.run(["git", "ls-files", "--error-unmatch", rel], cwd=ROOT,
                             stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode == 0
    if not tracked:
        return None  # new file: every line counts
    lines = set()
    for match in re.finditer(r"^@@ -\S+ \+(\d+)(?:,(\d+))? @@", run(["git", "diff", "-U0", "HEAD", "--", rel]), re.M):
        start, count = int(match.group(1)), int(match.group(2) or "1")
        lines.update(range(start, start + count))
    return lines


def main():
    try:
        path = json.load(sys.stdin).get("tool_input", {}).get("file_path", "")
    except ValueError:
        return 0
    rel = os.path.relpath(os.path.abspath(path), ROOT).replace(os.sep, "/")
    if not (rel.startswith("src/") and rel.endswith(".cs")) or not os.path.exists(path):
        return 0

    changed = changed_lines(rel)
    if changed is not None and not changed:
        return 0

    def is_changed(number):
        return changed is None or number in changed

    findings = []  # (line, rule, message)
    with open(path, encoding="utf-8-sig") as source:
        for number, text in enumerate(source, 1):
            if not is_changed(number) or text.lstrip().startswith("//"):
                continue
            for rule, pattern in TEXT_SENSORS:
                if pattern.search(text):
                    findings.append((number, rule, text.strip()[:100]))

    build = run(["dotnet", "build", "src/HL7lite.csproj", "-f", "netstandard2.0", "--no-restore", "-nologo",
                 "-p:HabitStrict=true", "-p:TreatWarningsAsErrors=false", "-clp:NoSummary"])
    diagnostic = re.compile(r"^(?P<file>[^\s(][^(]*)\((?P<line>\d+),\d+\): (?P<kind>warning|error) (?P<id>\w+): (?P<msg>.*?)(?: \[[^\]]*\])?$", re.M)
    seen = set()
    for match in diagnostic.finditer(build):
        file = os.path.relpath(match.group("file"), ROOT).replace(os.sep, "/")
        number, rule = int(match.group("line")), match.group("id")
        if match.group("kind") == "error":
            if (file, number, rule) not in seen:
                seen.add((file, number, rule))
                findings.append((number, "compile-error", "%s %s:%d %s" % (rule, file, number, match.group("msg"))))
        elif file == rel and is_changed(number) and (number, rule) not in seen:
            seen.add((number, rule))
            findings.append((number, rule, match.group("msg")))

    if not findings:
        return 0

    with open(os.path.join(ROOT, ".claude", "habits", "guidance.json"), encoding="utf-8") as handle:
        guidance = json.load(handle)
    by_smell = {}
    for number, rule, message in sorted(findings):
        by_smell.setdefault(guidance["rules"].get(rule, "other"), []).append((number, rule, message))

    out = ["Habit check on %s (changed lines only):" % rel]
    for smell, items in by_smell.items():
        out.append("")
        out.append("[%s] %s" % (smell, guidance["smells"].get(smell, "Fix the cause of the finding; do not suppress it.")))
        for number, rule, message in items[:8]:
            out.append("  line %d  %s  %s" % (number, rule, message))
        if len(items) > 8:
            out.append("  ... and %d more" % (len(items) - 8))
    sys.stderr.write("\n".join(out) + "\n")
    return 2


if __name__ == "__main__":
    sys.exit(main())
