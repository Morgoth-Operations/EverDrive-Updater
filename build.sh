#!/bin/sh
# Builds the single self-contained executable, ./edupdate, for this computer.
set -e
cd "$(dirname "$0")"

case "$(uname -s)" in
    Darwin) os=osx ;;
    Linux)  os=linux ;;
    *) echo "Use 'dotnet publish' directly on this platform (see README)." >&2; exit 1 ;;
esac

case "$(uname -m)" in
    arm64|aarch64) arch=arm64 ;;
    *) arch=x64 ;;
esac

dotnet publish edupdate.csproj -c Release -r "$os-$arch" --self-contained true \
    -p:DebugType=none -o publish --nologo -v quiet
cp publish/edupdate ./edupdate
echo "Built ./edupdate for $os-$arch"
