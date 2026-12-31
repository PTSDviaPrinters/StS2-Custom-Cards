#!/usr/bin/env bash
# Rebuild JohnColtonsCardpack and stage it into workshop/content/ for ModUploader.
set -euo pipefail
cd "$(dirname "$0")/.."

dotnet build Cardpack/JohnColtonsCardpack.csproj -c Release

mkdir -p workshop/content workshop/previews
cp Cardpack/bin/Release/net9.0/JohnColtonsCardpack.dll \
   Cardpack/bin/Release/net9.0/JohnColtonsCardpack.pck \
   Cardpack/JohnColtonsCardpack.json \
   workshop/content/
ls -la workshop/content
