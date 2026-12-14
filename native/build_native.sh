#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT_LIBS="$ROOT_DIR/app/Libs/arm64-v8a"
WORK_DIR="$ROOT_DIR/native-build"

mkdir -p "$OUT_LIBS" "$WORK_DIR"
cd "$WORK_DIR"

NDK_DIR=$(ls -d "$ANDROID_HOME"/ndk/* | sort -V | tail -n 1)
TOOLCHAIN="$NDK_DIR/build/cmake/android.toolchain.cmake"

echo "Using Android NDK: $NDK_DIR"

# 1. Compile GL4ES (OpenGL 2.1 -> OpenGL ES 2.0/3.0 wrapper)
if [ ! -d gl4es ]; then
  git clone --depth 1 https://github.com/ptitSeb/gl4es.git
fi
cmake -S gl4es -B build-gl4es -G Ninja   -DCMAKE_TOOLCHAIN_FILE="$TOOLCHAIN"   -DANDROID_ABI=arm64-v8a   -DANDROID_PLATFORM=android-26   -DNOX11=ON   -DGLX_STUBS=ON   -DEGL_WRAPPER=OFF   -DDEFAULT_ES=2   -DSTATICLIB=OFF   -DCMAKE_CXX_SCAN_FOR_MODULES=OFF   -DCMAKE_POLICY_VERSION_MINIMUM=3.5
cmake --build build-gl4es
GL_SO=$(find gl4es build-gl4es -type f -name "libGL.so*" | head -n 1)
test -n "$GL_SO"
cp -L "$GL_SO" "$OUT_LIBS/libGL.so"
test -s "$OUT_LIBS/libGL.so"

# 2. Compile OpenAL Soft (3D Spatial Audio)
if [ ! -d openal-soft ]; then
  git clone --depth 1 --branch 1.23.1 https://github.com/kcat/openal-soft.git
fi
cmake -S openal-soft -B build-openal -G Ninja   -DCMAKE_TOOLCHAIN_FILE="$TOOLCHAIN"   -DANDROID_ABI=arm64-v8a   -DANDROID_PLATFORM=android-26   -DLIBTYPE=SHARED   -DALSOFT_UTILS=OFF   -DALSOFT_EXAMPLES=OFF   -DALSOFT_TESTS=OFF   -DCMAKE_CXX_SCAN_FOR_MODULES=OFF   -DCMAKE_POLICY_VERSION_MINIMUM=3.5
cmake --build build-openal
AL_SO=$(find openal-soft build-openal -type f -name "libopenal.so*" | head -n 1)
test -n "$AL_SO"
cp -L "$AL_SO" "$OUT_LIBS/libopenal.so"
test -s "$OUT_LIBS/libopenal.so"

echo "Native libraries built successfully:"
ls -lh "$OUT_LIBS"
