#!/usr/bin/env bash
# SessionStart for cloud sessions: maintainer git identity and a .NET SDK.
[ "$CLAUDE_CODE_REMOTE" = "true" ] || exit 0
dir="${CLAUDE_PROJECT_DIR:-.}"
git -C "$dir" config user.name "domibies"
git -C "$dir" config user.email "8329215+domibies@users.noreply.github.com"
if ! command -v dotnet >/dev/null 2>&1; then
  (apt-get update -qq && apt-get install -y -qq --no-install-recommends dotnet-sdk-8.0) >/dev/null 2>&1 \
    || echo "dotnet SDK install failed; install dotnet-sdk-8.0 manually" >&2
fi
exit 0
