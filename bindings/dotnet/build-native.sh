#!/usr/bin/env bash
# Build the native tracks-rs library for every platform this host can target and
# copy the artifacts into the NuGet layout and the Unity package.
#
# Usage:
#   ./build-native.sh                 # build all targets available on this host
#   ./build-native.sh linux-x64       # build selected targets
#
# Targets: linux-x64, win-x64, android, macos, ios
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
RUNTIMES="$HERE/src/TracksRs/runtimes"
UNITY_ROOT="$HERE/../unity"
UNITY_PLUGINS="$UNITY_ROOT/Runtime/Plugins"
ANDROID_NDK="${ANDROID_NDK_HOME:-$HOME/Android/Sdk/ndk/28.2.13676358}"

FEATURES="json,ffi"

if [ "$#" -gt 0 ]; then
	TARGETS=("$@")
else
	TARGETS=(managed linux-x64 win-x64 android)
	if [[ "$(uname -s)" == "Darwin" ]]; then
		TARGETS+=(macos ios)
	fi
fi

mkdir -p "$RUNTIMES" "$UNITY_PLUGINS"

have_cmd() { command -v "$1" >/dev/null 2>&1; }

cargo_build() {
	cargo build --manifest-path "$ROOT/Cargo.toml" --release --features "$FEATURES" "$@"
}

install_lib() {
	local source="$1" dest="$2" unity_dest="$3"
	mkdir -p "$(dirname "$dest")" "$(dirname "$unity_dest")"
	cp "$source" "$dest"
	cp "$source" "$unity_dest"
	echo "  -> $dest"
}

build_linux_x64() {
	echo "== linux-x64"
	cargo_build
	install_lib "$ROOT/target/release/libtracks_rs.so" \
		"$RUNTIMES/linux-x64/native/libtracks_rs.so" \
		"$UNITY_PLUGINS/Linux/x86_64/libtracks_rs.so"
}

build_win_x64() {
	echo "== win-x64"
	case "$(uname -s)" in
		MINGW* | MSYS* | CYGWIN*)
			# Native Windows host (Git Bash/MSYS2): build with the MSVC toolchain.
			cargo_build --target x86_64-pc-windows-msvc
			install_lib "$ROOT/target/x86_64-pc-windows-msvc/release/tracks_rs.dll" \
				"$RUNTIMES/win-x64/native/tracks_rs.dll" \
				"$UNITY_PLUGINS/Windows/x86_64/tracks_rs.dll"
			return
			;;
	esac
	if ! rustup target list --installed | grep -qx 'x86_64-pc-windows-gnu'; then
		echo "  skipping: rustup target x86_64-pc-windows-gnu is not installed" >&2
		return
	fi
	if ! have_cmd x86_64-w64-mingw32-gcc; then
		echo "  skipping: install mingw-w64 (x86_64-w64-mingw32-gcc)" >&2
		return
	fi
	cargo_build --target x86_64-pc-windows-gnu
	install_lib "$ROOT/target/x86_64-pc-windows-gnu/release/tracks_rs.dll" \
		"$RUNTIMES/win-x64/native/tracks_rs.dll" \
		"$UNITY_PLUGINS/Windows/x86_64/tracks_rs.dll"
}

build_android() {
	echo "== android"
	if ! have_cmd cargo-ndk; then
		echo "  skipping: cargo-ndk is not installed (cargo install cargo-ndk)" >&2
		return
	fi
	if [ ! -d "$ANDROID_NDK" ]; then
		echo "  skipping: Android NDK not found at $ANDROID_NDK" >&2
		return
	fi
	export ANDROID_NDK_HOME="$ANDROID_NDK"
	local out="$ROOT/target/android-jni"
	cargo ndk -t arm64-v8a -t armeabi-v7a -t x86_64 -o "$out" \
		build --manifest-path "$ROOT/Cargo.toml" --release --features "$FEATURES"

	install_lib "$out/arm64-v8a/libtracks_rs.so" \
		"$RUNTIMES/android-arm64/native/libtracks_rs.so" \
		"$UNITY_PLUGINS/Android/arm64-v8a/libtracks_rs.so"
	install_lib "$out/armeabi-v7a/libtracks_rs.so" \
		"$RUNTIMES/android-arm/native/libtracks_rs.so" \
		"$UNITY_PLUGINS/Android/armeabi-v7a/libtracks_rs.so"
	install_lib "$out/x86_64/libtracks_rs.so" \
		"$RUNTIMES/android-x64/native/libtracks_rs.so" \
		"$UNITY_PLUGINS/Android/x86_64/libtracks_rs.so"
}

build_macos() {
	echo "== macos"
	if ! have_cmd lipo; then
		echo "  skipping: lipo not found (macOS builds need the Xcode command line tools)" >&2
		return
	fi
	local target
	for target in aarch64-apple-darwin x86_64-apple-darwin; do
		if ! rustup target list --installed | grep -qx "$target"; then
			rustup target add "$target"
		fi
		cargo_build --target "$target"
	done
	# One universal dylib so the plugin loads in both Apple Silicon and Intel
	# Editors and players (the Unity meta marks it AnyCPU / OSXUniversal).
	local universal="$ROOT/target/universal-apple-darwin/release/libtracks_rs.dylib"
	mkdir -p "$(dirname "$universal")"
	lipo -create \
		"$ROOT/target/aarch64-apple-darwin/release/libtracks_rs.dylib" \
		"$ROOT/target/x86_64-apple-darwin/release/libtracks_rs.dylib" \
		-output "$universal"
	install_lib "$universal" \
		"$RUNTIMES/osx-arm64/native/libtracks_rs.dylib" \
		"$UNITY_PLUGINS/macOS/libtracks_rs.dylib"
	mkdir -p "$RUNTIMES/osx-x64/native"
	cp "$universal" "$RUNTIMES/osx-x64/native/libtracks_rs.dylib"
}

build_ios() {
	echo "== ios"
	if ! rustup target list --installed | grep -qx 'aarch64-apple-ios'; then
		rustup target add aarch64-apple-ios aarch64-apple-ios-sim
	fi
	cargo_build --target aarch64-apple-ios
	cargo_build --target aarch64-apple-ios-sim
	mkdir -p "$RUNTIMES/ios-arm64/native" "$UNITY_PLUGINS/iOS"
	lipo -create \
		"$ROOT/target/aarch64-apple-ios/release/libtracks_rs.a" \
		"$ROOT/target/aarch64-apple-ios-sim/release/libtracks_rs.a" \
		-output "$RUNTIMES/ios-arm64/native/libtracks_rs.a"
	cp "$RUNTIMES/ios-arm64/native/libtracks_rs.a" "$UNITY_PLUGINS/iOS/libtracks_rs.a"
	echo "  -> $RUNTIMES/ios-arm64/native/libtracks_rs.a"
}

build_managed() {
	echo "== managed"
	if ! have_cmd dotnet; then
		echo "  skipping: the .NET SDK is not installed" >&2
		return
	fi
	dotnet build "$HERE/TracksRs.slnx" -c Release
	mkdir -p "$UNITY_ROOT/Runtime/Managed"
	cp "$HERE/src/TracksRs/bin/Release/netstandard2.1/TracksRs.dll" \
		"$UNITY_ROOT/Runtime/Managed/TracksRs.dll"
	if [ -f "$HERE/src/TracksRs/bin/Release/netstandard2.1/TracksRs.xml" ]; then
		cp "$HERE/src/TracksRs/bin/Release/netstandard2.1/TracksRs.xml" \
			"$UNITY_ROOT/Runtime/Managed/TracksRs.xml"
	fi
	echo "  -> $UNITY_ROOT/Runtime/Managed/TracksRs.dll"
}

for target in "${TARGETS[@]}"; do
	case "$target" in
		managed) build_managed ;;
		linux-x64) build_linux_x64 ;;
		win-x64) build_win_x64 ;;
		android) build_android ;;
		macos) build_macos ;;
		ios) build_ios ;;
		*)
			echo "unknown target: $target" >&2
			exit 2
			;;
	esac
done

if have_cmd python3; then
	python3 "$HERE/../scripts/generate-unity-metas.py" "$UNITY_ROOT"
fi

echo
echo "Native libraries are in $RUNTIMES"
echo "Unity package is in $UNITY_ROOT"
