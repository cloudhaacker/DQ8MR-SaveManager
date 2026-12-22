#!/usr/bin/env bash
# Builds the mod DLL with the Mono compiler against the game's own DLLs.
# Usage: ./build.sh MANAGED_DIR MELONLOADER_DIR [OUT_DIR]
#   MANAGED_DIR      the game's DQ8MR_Data/Managed folder
#   MELONLOADER_DIR  the game's MelonLoader folder (the one holding MelonLoader.dll, 0Harmony.dll and Mono.Cecil.dll)
set -euo pipefail
managed=${1:?game Managed directory}
melon=${2:?MelonLoader directory}
out=${3:-out}
here=$(cd "$(dirname "$0")" && pwd)
version=$(grep -o 'Version = "[^"]*"' "$here/src/SaveManagerMod.cs" | cut -d'"' -f2)
mkdir -p "$out/ref"

# A build-only copy of the game's code with everything public, so the screen can implement the toolkit's ISubScreen.
mcs -nowarn:1701,1702 -r:"$melon/Mono.Cecil.dll" -out:"$out/ref/Publicize.exe" "$here/tools/Publicize.cs"
cp "$melon/Mono.Cecil.dll" "$out/ref/"
mono "$out/ref/Publicize.exe" "$managed/Assembly-CSharp.dll" "$out/ref/Assembly-CSharp.dll"

mcs -target:library -nostdlib -noconfig -nowarn:1701,1702 -out:"$out/DQ8MRSaveManager.dll" \
  -r:"$managed/mscorlib.dll" -r:"$managed/System.dll" -r:"$managed/System.Core.dll" \
  -r:"$managed/UnityEngine.dll" -r:"$managed/UnityEngine.CoreModule.dll" -r:"$managed/UnityEngine.IMGUIModule.dll" -r:"$managed/UnityEngine.TextRenderingModule.dll" \
  -r:"$out/ref/Assembly-CSharp.dll" \
  -r:"$melon/MelonLoader.dll" -r:"$melon/0Harmony.dll" \
  "$here"/src/*.cs
echo "built $out/DQ8MRSaveManager.dll (version $version)"

# Release zip: the DLL (no version in its name, so updates just replace it) plus the install note.
rm -f "$out/DQ8MRSaveManager-$version.zip"
(cd "$out" && cp "$here/dist/README.txt" README.txt && zip -q "DQ8MRSaveManager-$version.zip" DQ8MRSaveManager.dll README.txt && rm README.txt)
echo "packed $out/DQ8MRSaveManager-$version.zip"
