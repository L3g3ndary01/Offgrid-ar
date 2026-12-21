#!/usr/bin/env bash
# Builds Builds/Android/OFFGRID_AR.apk from the command line (macOS or Linux).
# Needs Unity 6000.3 with Android Build Support (SDK, NDK, OpenJDK).
# If Unity is installed in another place or version, set UNITY first:
#   export UNITY="/Applications/Unity/Hub/Editor/6000.3.0f1/Unity.app/Contents/MacOS/Unity"

set -u

if [ -z "${UNITY:-}" ]; then
  if [ -x "/Applications/Unity/Hub/Editor/6000.3.0f1/Unity.app/Contents/MacOS/Unity" ]; then
    UNITY="/Applications/Unity/Hub/Editor/6000.3.0f1/Unity.app/Contents/MacOS/Unity"
  elif [ -x "$HOME/Unity/Hub/Editor/6000.3.0f1/Editor/Unity" ]; then
    UNITY="$HOME/Unity/Hub/Editor/6000.3.0f1/Editor/Unity"
  fi
fi

if [ -z "${UNITY:-}" ] || [ ! -x "$UNITY" ]; then
  echo "Unity not found. Set UNITY to your Unity executable and run this file again."
  exit 1
fi

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "$ROOT/Builds/Android"

"$UNITY" -batchmode -quit -projectPath "$ROOT" -executeMethod Offgrid.EditorTools.OffgridProjectBuilder.BuildAndroidFromCli -logFile "$ROOT/Builds/Android/build.log"
STATUS=$?
if [ $STATUS -ne 0 ]; then
  echo "Build failed (exit $STATUS). Read Builds/Android/build.log for the errors."
  exit $STATUS
fi

echo "APK ready: $ROOT/Builds/Android/OFFGRID_AR.apk"
