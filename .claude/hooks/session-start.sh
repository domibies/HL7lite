#!/usr/bin/env bash
# SessionStart for cloud sessions: make sure a .NET SDK is available.
[ "$CLAUDE_CODE_REMOTE" = "true" ] || exit 0
if ! command -v dotnet >/dev/null 2>&1; then
  (apt-get update -qq && apt-get install -y -qq --no-install-recommends dotnet-sdk-8.0) >/dev/null 2>&1 \
    || echo "dotnet SDK install failed; install dotnet-sdk-8.0 manually" >&2
fi
exit 0
