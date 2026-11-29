#!/usr/bin/env bash
# PreToolUse(Bash) guard: commits must use the maintainer identity and carry no AI attribution.
input=$(cat)
printf '%s' "$input" | grep -Eq 'git +(commit|merge|tag|rebase|cherry-pick|revert)|gh +pr' || exit 0

if printf '%s' "$input" | grep -Eiq 'Co-Authored-By: *Claude|Claude-Session:|Generated with \[?Claude|noreply@anthropic\.com|claude\.ai/code/session'; then
  echo "Blocked: no AI attribution in commits, tags or PRs (CLAUDE.md > Git). Remove the Co-Authored-By / Claude-Session / 'Generated with' lines and retry." >&2
  exit 2
fi

expected='8329215+domibies@users.noreply.github.com'
dir="${CLAUDE_PROJECT_DIR:-.}"
actual=$(git -C "$dir" config user.email 2>/dev/null)
if [ "$actual" != "$expected" ]; then
  echo "Blocked: git user.email is '$actual'. Run: git config user.name domibies && git config user.email $expected" >&2
  exit 2
fi
exit 0
