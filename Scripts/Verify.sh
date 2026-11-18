#!/usr/bin/env bash
# Verification for the Native repository. Run from anywhere: bash Scripts/Verify.sh
# Local (Windows Git Bash) and CI (Linux) run the same steps.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

REPO_NAME="Native"
FAILED_STEPS=()
SKIPPED_STEPS=()

# Converts a path to the form native tools expect (mixed Windows form under Git Bash, unchanged elsewhere).
native_path() {
  if command -v cygpath >/dev/null 2>&1; then
    cygpath -m "$1"
  else
    printf '%s' "$1"
  fi
}

# step "<name>" <command...>: runs the command, records a failure and continues with the next step.
step() {
  local name="$1"
  shift
  echo
  echo "==> $name"
  if "$@"; then
    echo "<== OK: $name"
  else
    echo "<== FAILED: $name"
    FAILED_STEPS+=("$name")
  fi
}

skip() {
  echo
  echo "==> SKIPPED: $1"
  SKIPPED_STEPS+=("$1")
}

finish() {
  echo
  echo "================ verify summary ($REPO_NAME) ================"
  if [ "${#SKIPPED_STEPS[@]}" -gt 0 ]; then
    printf 'skipped: %s\n' "${SKIPPED_STEPS[@]}"
  fi
  if [ "${#FAILED_STEPS[@]}" -gt 0 ]; then
    printf 'FAILED: %s\n' "${FAILED_STEPS[@]}"
    exit 1
  fi
  echo "All steps passed."
}


# --- Formatting (whitespace and style, whole solution) ---
step "dotnet format whitespace" dotnet format whitespace Native.slnx --verify-no-changes
step "dotnet format style" dotnet format style Native.slnx --verify-no-changes --severity warn

# --- Build ---
step "build Native.Core" dotnet build App/Native.Core/Native.Core.csproj
step "build desktop app (net10.0)" dotnet build App/Native/Native.csproj -f net10.0
step "build Native.Core.Tests" dotnet build Tests/Native.Core.Tests/Native.Core.Tests.csproj
step "build Native.VisualTests" dotnet build Tests/Native.VisualTests/Native.VisualTests.csproj -f net10.0

# --- Android build, only when an SDK is available (a local checkout next to .tools, or the environment) ---
android_build() {
  local sdk="${AndroidSdkDirectory:-${ANDROID_SDK_ROOT:-${ANDROID_HOME:-}}}"
  local jdk="${JavaSdkDirectory:-${JAVA_HOME_21:-}}"
  local tools="$ROOT/../.tools"

  if [ -z "$sdk" ] && [ -d "$tools/android-sdk" ]; then
    sdk="$tools/android-sdk"
  fi

  if [ -z "$jdk" ] && [ -d "$tools/jdk-21" ]; then
    jdk="$tools/jdk-21"
  fi

  if [ -z "$sdk" ] || [ ! -d "$sdk" ]; then
    return 2
  fi

  local args=(-f net10.0-android "-p:AndroidSdkDirectory=$(native_path "$sdk")" -p:RuntimeIdentifier=android-arm64)
  if [ -n "$jdk" ] && [ -d "$jdk" ]; then
    args+=("-p:JavaSdkDirectory=$(native_path "$jdk")")
  fi

  dotnet build App/Native/Native.csproj "${args[@]}"
}

echo
echo "==> build Android app (net10.0-android)"
android_code=0
android_build || android_code=$?
if [ "$android_code" -eq 0 ]; then
  echo "<== OK: Android build"
elif [ "$android_code" -eq 2 ]; then
  echo "No Android SDK found (AndroidSdkDirectory, ANDROID_SDK_ROOT, ANDROID_HOME, or ../.tools/android-sdk): skipping the Android build."
  SKIPPED_STEPS+=("Android build")
else
  echo "<== FAILED: Android build"
  FAILED_STEPS+=("Android build")
fi

# --- Tests (global.json selects Microsoft.Testing.Platform) ---
step "Native.Core.Tests" dotnet test --project Tests/Native.Core.Tests/Native.Core.Tests.csproj --no-build

# --- Visual harness (headless): fail on a non-zero exit or any FAIL line ---
visual_harness() {
  local output
  output="$(mktemp -d)"
  local log="$output/harness.log"
  local code=0

  dotnet run --no-build --project Tests/Native.VisualTests/Native.VisualTests.csproj -f net10.0 -- "$(native_path "$output")" 2>&1 | tee "$log" || code=$?

  if [ "$code" -ne 0 ]; then
    echo "The visual harness exited with code $code."
    return 1
  fi

  if grep -E '(^|[^A-Za-z])FAIL([^A-Za-z]|$)' "$log" >/dev/null; then
    echo "The visual harness reported FAIL lines:"
    grep -E '(^|[^A-Za-z])FAIL([^A-Za-z]|$)' "$log"
    return 1
  fi
}

step "visual harness" visual_harness

finish
