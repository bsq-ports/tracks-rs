# Bindings

This directory contains language bindings built on top of the `tracks-rs` C ABI in [`../src/ffi`](../src/ffi) (declared in [`../shared/bindings.h`](../shared/bindings.h)).

| Binding | Directory | Targets |
| --- | --- | --- |
| .NET / Unity | [`dotnet`](dotnet) | .NET Standard 2.0, .NET 10 |
| Unity package | [`unity`](unity) | Unity 2019.4+, Windows/Linux/Android prebuilt |

## Panic safety

Rust aborts the process when a panic unwinds out of an `extern "C"` function. Every exported function is wrapped by a panic firewall ([`../src/ffi/guard.rs`](../src/ffi/guard.rs)) that catches the panic, stores the message in a thread-local slot, and returns a default value. Bindings read that slot and raise a normal host exception instead of crashing.

See [`dotnet/README.md`](dotnet/README.md#panic-safety) for the managed API and [`../tests/ffi_panic_safety.rs`](../tests/ffi_panic_safety.rs) for the Rust regression tests.

## Regenerating the C header

```bash
cargo build --features json,ffi
```

`shared/bindings.h` is written by `build.rs` via cbindgen. Keep it in sync whenever the FFI surface changes, then rebuild the bindings.

## Building the .NET and Unity artifacts

```bash
cd dotnet
./build-native.sh                     # all targets this host supports
./build-native.sh managed linux-x64   # or pick targets
dotnet run --project tests/TracksRs.SmokeTests -c Release
dotnet pack src/TracksRs/TracksRs.csproj -c Release
```

`build-native.sh` copies each native library into both `dotnet/src/TracksRs/runtimes/<rid>/native/` (NuGet) and `unity/Runtime/Plugins/` (UPM), rebuilds the managed assembly, and refreshes the Unity `.meta` files with [`scripts/generate-unity-metas.py`](scripts/generate-unity-metas.py).

Cross-compilation requirements are listed in [`dotnet/README.md`](dotnet/README.md#building-from-source). macOS/iOS artifacts can only be produced on a macOS host.

## Native layouts

The managed struct definitions in [`dotnet/src/TracksRs/Interop/NativeTypes.cs`](dotnet/src/TracksRs/Interop/NativeTypes.cs) mirror the `#[repr(C)]` types in `src/ffi/types.rs` exactly. If you change a native struct, update both sides and bump the managed package version.
