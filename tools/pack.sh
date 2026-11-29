#!/usr/bin/env bash
# Requiere GNU tar (--transform).
# Crea dist/com.levelbuilder.core-<version>.tgz (formato npm: prefijo package/), sin Tests/.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PKG="$ROOT/Packages/com.levelbuilder.core"
JSON="$PKG/package.json"

VERSION="$(sed -nE 's/^[[:space:]]*"version"[[:space:]]*:[[:space:]]*"([^"]+)".*/\1/p' "$JSON" | head -1)"
[ -n "$VERSION" ] || { echo "No se pudo leer la versión de $JSON" >&2; exit 1; }

mkdir -p "$ROOT/dist"
OUT="$ROOT/dist/com.levelbuilder.core-$VERSION.tgz"
rm -f "$OUT"
tar -czf "$OUT" -C "$ROOT/Packages" \
  --transform 's,^com\.levelbuilder\.core,package,' \
  --exclude='com.levelbuilder.core/Tests' \
  --exclude='com.levelbuilder.core/Tests.meta' \
  com.levelbuilder.core
echo "$OUT"
