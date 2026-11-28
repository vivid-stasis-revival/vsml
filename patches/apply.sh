#!/bin/sh
set -eu

root=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
utmt="$root/UndertaleModTool"
patch="$root/patches/undertale-mod-tool-child-script-indices.patch"

if ! test -f "$utmt/UndertaleModLib/Compiler/CompileGroup.cs"; then
    printf '%s
' 'Initialize the UndertaleModTool submodule before you apply the patch.' >&2
    exit 1
fi

if git -C "$utmt" apply --reverse --check "$patch" 2>/dev/null; then
    printf '%s
' 'The child script index patch is already applied.'
else
    git -C "$utmt" apply --check "$patch"
    git -C "$utmt" apply "$patch"
    printf '%s
' 'Applied the child script index patch.'
fi
