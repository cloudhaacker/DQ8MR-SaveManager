#!/usr/bin/env bash
# Builds the mod DLL with the Mono compiler against the game's own DLLs.
# Usage: ./build.sh MANAGED_DIR MELONLOADER_DIR [OUT_DIR]
#   MANAGED_DIR      the game's DQ8MR_Data/Managed folder
#   MELONLOADER_DIR  the game's MelonLoader folder (the one holding MelonLoader.dll and 0Harmony.dll)
set -euo pipefail
managed=${1:?game Managed directory}
melon=${2:?MelonLoader directory}
out=${3:-out}
here=$(cd "$(dirname "$0")" && pwd)
version=$(grep -o 'Version = "[^"]*"' "$here/src/SaveManagerMod.cs" | cut -d'"' -f2)
mkdir -p "$out"
mcs -target:library -nostdlib -noconfig -nowarn:1701,1702 -out:"$out/DQ8MRSaveManager-ver$version.dll" \
  -r:"$managed/mscorlib.dll" -r:"$managed/System.dll" -r:"$managed/System.Core.dll" \
  -r:"$managed/UnityEngine.dll" -r:"$managed/UnityEngine.CoreModule.dll" \
  -r:"$melon/MelonLoader.dll" -r:"$melon/0Harmony.dll" \
  "$here"/src/*.cs
echo "built $out/DQ8MRSaveManager-ver$version.dll"
