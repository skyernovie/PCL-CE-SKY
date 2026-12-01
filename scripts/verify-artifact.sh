#!/usr/bin/env bash
# 校验发布产物的原生库隔离与 PDB 清理。
# 用法：scripts/verify-artifact.sh <rid> <dir>
set -euo pipefail

RID="${1:?usage: verify-artifact.sh <rid> <dir>}"
DIR="${2:?usage: verify-artifact.sh <rid> <dir>}"
fail() { echo "[artifact] $*" >&2; exit 1; }
[ -d "$DIR" ] || fail "missing directory: $DIR"

if [ -n "$(find "$DIR" -maxdepth 1 -name '*.pdb' -print -quit)" ]; then
  fail "PDB files found in Beta/Release artifact"
fi

win_native=(av_libglesv2.dll e_sqlite3.dll libSkiaSharp.dll libHarfBuzzSharp.dll miniaudioex.dll)

case "$RID" in
  win-*)
    if [ -n "$(find "$DIR" -maxdepth 1 \( -name '*.so' -o -name '*.dylib' \) -print -quit)" ]; then
      fail "非 Windows 原生文件出现在 Windows 产物中"
    fi
    for name in "${win_native[@]}"; do
      [ -e "$DIR/$name" ] || fail "missing Windows native library: $name"
    done
    ;;
  *) fail "unsupported RID: $RID" ;;
esac

echo "[artifact] $RID OK ($DIR)"
