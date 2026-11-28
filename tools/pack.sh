#!/usr/bin/env bash
# Crea dist/com.levelbuilder.core-<version>.tgz (formato npm: prefijo package/), sin Tests/.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PKG="$ROOT/Packages/com.levelbuilder.core"
JSON="$PKG/package.json"

if command -v node >/dev/null 2>&1; then
  VERSION="$(node -p "require(process.argv[1]).version" "$JSON")"
else
  VERSION="$(grep -m1 '"version"' "$JSON" | sed -E 's/.*"version"[[:space:]]*:[[:space:]]*"([^"]+)".*/\1/')"
fi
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
