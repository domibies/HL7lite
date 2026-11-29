#!/usr/bin/env bash
# PreToolUse(Bash) guard: commits must not use a tool identity and carry no AI attribution.
input=$(cat)
printf '%s' "$input" | grep -Eq 'git +(commit|merge|tag|rebase|cherry-pick|revert)|gh +pr' || exit 0

if printf '%s' "$input" | grep -Eiq 'Co-Authored-By: *Claude|Claude-Session:|Generated with \[?Claude|noreply@anthropic\.com|claude\.ai/code/session'; then
  echo "Blocked: no AI attribution in commits, tags or PRs (CLAUDE.md > Git). Remove the Co-Authored-By / Claude-Session / 'Generated with' lines and retry." >&2
  exit 2
fi

dir="${CLAUDE_PROJECT_DIR:-.}"
author=$(git -C "$dir" var GIT_AUTHOR_IDENT 2>/dev/null)
committer=$(git -C "$dir" var GIT_COMMITTER_IDENT 2>/dev/null)
if printf '%s\n%s' "$author" "$committer" | grep -Eiq 'anthropic\.com|^Claude '; then
  echo "Blocked: git is configured with a tool identity. Author and committer must be the repository maintainer; ask the maintainer which identity to use (git config user.name / user.email, or the GIT_AUTHOR_* and GIT_COMMITTER_* environment variables)." >&2
  exit 2
fi
exit 0
