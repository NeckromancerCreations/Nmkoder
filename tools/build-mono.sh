#!/bin/bash
# Builds Nmkoder 2 (.NET Framework 4.8 WinForms) on Linux without Visual Studio or NuGet.
#
# Requirements:
#   * .NET SDK 8 (only its Roslyn compiler, csc.dll, is used)
#   * mono-devel (for resgen and the .NET Framework 4.8 reference assemblies in /usr/lib/mono/4.8-api)
#   * The third party libraries as plain DLLs in one folder (LIBS), e.g. taken from the NuGet packages
#     listed in ff-utils-winforms/packages.config:
#       CircularProgressBar Crc32.NET Cyotek.Windows.Forms.TabList DiskDetector HTAlt.Standart HTAlt.WinForms
#       Magick.NET-Q16-AnyCPU Magick.NET.Core Microsoft.WindowsAPICodePack Microsoft.WindowsAPICodePack.Shell
#       Newtonsoft.Json OxyPlot Tulpep.NotificationWindow WinFormAnimation
#       (+ runtime only: System.Diagnostics.DiagnosticSource System.Drawing.Common System.Security.Principal.Windows)
#
# Usage: LIBS=/path/to/dlls tools/build-mono.sh [output dir]      (default output: ./build-out)
# Output: Nmkoder.exe, Nmkoder.exe.config (from App.config), lib/*.dll, the updater scripts, README.txt, LICENSE
set -e

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SRC="$ROOT/ff-utils-winforms"
OUT="$(realpath -m "${1:-$ROOT/build-out}")"
OBJ="$OUT/.obj"
LIB="${LIBS:?Set LIBS to the folder containing the library DLLs}"
REF=/usr/lib/mono/4.8-api
CSC="$(ls -d /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll /usr/share/dotnet/sdk/*/Roslyn/bincore/csc.dll 2>/dev/null | sort -V | tail -1)"
[ -f "$CSC" ] || { echo "csc.dll not found (install the .NET SDK)"; exit 1; }
[ -d "$REF" ] || { echo "$REF not found (install mono-devel)"; exit 1; }

rm -rf "$OBJ"; mkdir -p "$OUT" "$OBJ"
cd "$SRC"

# .resx -> .resources, named like MSBuild does (namespace of the matching .cs + class name)
RES=()
while IFS= read -r f; do
  rel="${f#./}"; base="${rel%.resx}"; cs="$base.cs"
  if [ -f "$cs" ]; then
    name="$(grep -m1 -oP '^\s*namespace\s+\K[\w.]+' "$cs").$(basename "$base")"
  else
    name="Nmkoder.$(echo "$base" | tr '/' '.')"
  fi
  (cd "$(dirname "$rel")" && resgen /useSourcePath "$(basename "$rel")" "$OBJ/$name.resources" >/dev/null) || { echo "resgen failed: $rel"; exit 1; }
  RES+=("-resource:$OBJ/$name.resources")
done < <(find . -name '*.resx')

REFS=()
for r in mscorlib System System.Core System.Data System.Drawing System.Windows.Forms System.Windows.Forms.DataVisualization \
         System.Xml System.Xml.Linq System.Management System.Net.Http System.IO.Compression System.IO.Compression.FileSystem \
         System.Numerics System.Runtime.Serialization System.Design Microsoft.VisualBasic Microsoft.CSharp \
         System.ComponentModel.Composition System.Configuration System.Deployment; do
  [ -f "$REF/$r.dll" ] && REFS+=("-r:$REF/$r.dll")
done
for r in "$REF"/Facades/*.dll; do REFS+=("-r:$r"); done
for d in CircularProgressBar Crc32.NET Cyotek.Windows.Forms.TabList DiskDetector HTAlt.Standart HTAlt.WinForms \
         Magick.NET-Q16-AnyCPU Magick.NET.Core Microsoft.WindowsAPICodePack Microsoft.WindowsAPICodePack.Shell \
         Newtonsoft.Json OxyPlot Tulpep.NotificationWindow WinFormAnimation; do
  [ -f "$LIB/$d.dll" ] || { echo "Missing library: $LIB/$d.dll"; exit 1; }
  REFS+=("-r:$LIB/$d.dll")
done

find . -name '*.cs' -not -path './obj/*' -not -path './bin/*' > "$OBJ/files.txt"
dotnet "$CSC" -nologo -noconfig -nostdlib -target:winexe -platform:anycpu -optimize+ -deterministic \
  -langversion:latest -nowarn:CS0168,CS0219,CS0162,CS0414,CS0649,CS0169,CS1998,CS4014,CS0108,CS0612,CS0618 \
  -win32icon:nmkoder.ico -win32manifest:"$SRC/app.manifest" -out:"$OUT/Nmkoder.exe" "${REFS[@]}" "${RES[@]}" @"$OBJ/files.txt"

cp "$SRC/App.config" "$OUT/Nmkoder.exe.config"
rm -rf "$OUT/lib"; mkdir -p "$OUT/lib"
for d in "$LIB"/*.dll; do case "$(basename "$d")" in Costura.dll|System.Management.Automation.dll) ;; *) cp "$d" "$OUT/lib/";; esac; done
cp "$SRC/Update-FFmpeg.ps1" "$SRC/Update-Av1an.ps1" "$OUT/"
cp "$ROOT/release/README.txt" "$OUT/README.txt"
cp "$ROOT/LICENSE" "$OUT/LICENSE.txt"
rm -rf "$OBJ"
echo "BUILD OK -> $OUT"
