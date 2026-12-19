#!/bin/sh
# Build the Linux x86-64 face solver from this folder.
# Usage: ./build_linux.sh [OUTPUT_DIR]   (default: current directory)
# Copy the result to ../Plugins/x86_64/ to replace the shipped library.
set -eu
here=$(cd "$(dirname "$0")" && pwd)
out=${1:-.}
mkdir -p "$out"
out=$(cd "$out" && pwd)
cd "$here"
${CXX:-g++} -std=c++20 -O3 -fvisibility=hidden -fvisibility-inlines-hidden -fwrapv \
    -ffp-contract=off -fno-math-errno -fPIC -shared -Wl,-z,defs -Wl,-z,relro,-z,now \
    -o "$out/libAtelierFace.so" face.cpp
echo "$out/libAtelierFace.so"
