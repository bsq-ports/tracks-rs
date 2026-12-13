#!/usr/bin/env python3
"""Generate deterministic Unity .meta files for the UPM package.

Unity expects a .meta file next to every asset (files and folders) inside a
package. Unity can generate them on import, but packages that are installed
read-only or consumed from a registry should ship stable GUIDs so references
survive updates.

The GUID is derived from the asset path, so running this script repeatedly
never changes an existing asset's GUID.

Usage:
    python3 generate-unity-metas.py [package-root]
"""

from __future__ import annotations

import hashlib
import pathlib
import sys

DEFAULT_ROOT = pathlib.Path(__file__).resolve().parents[2] / "unity"

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:\x20
  assetBundleName:\x20
  assetBundleVariant:\x20
"""

TEXT_META = """fileFormatVersion: 2
guid: {guid}
TextScriptImporter:
  externalObjects: {{}}
  userData:\x20
  assetBundleName:\x20
  assetBundleVariant:\x20
"""

DEFAULT_META = """fileFormatVersion: 2
guid: {guid}
DefaultImporter:
  externalObjects: {{}}
  userData:\x20
  assetBundleName:\x20
  assetBundleVariant:\x20
"""

MANAGED_PLUGIN_META = """fileFormatVersion: 2
guid: {guid}
PluginImporter:
  externalObjects: {{}}
  serializedVersion: 2
  iconMap: {{}}
  executionOrder: {{}}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
  - first:
      Any:\x20
    second:
      enabled: 1
      settings: {{}}
  - first:
      Editor: Editor
    second:
      enabled: 1
      settings:
        DefaultValueInitialized: true
  userData:\x20
  assetBundleName:\x20
  assetBundleVariant:\x20
"""

NATIVE_PLUGIN_META = """fileFormatVersion: 2
guid: {guid}
PluginImporter:
  externalObjects: {{}}
  serializedVersion: 2
  iconMap: {{}}
  executionOrder: {{}}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
  - first:
      Any:\x20
    second:
      enabled: 0
      settings: {{}}
  - first:
      Editor: Editor
    second:
      enabled: {editor_enabled}
      settings:
        CPU: {cpu}
        DefaultValueInitialized: true
{editor_os_line}  - first:
      Standalone: {standalone}
    second:
      enabled: {standalone_enabled}
      settings:
        CPU: {cpu}
  userData:\x20
  assetBundleName:\x20
  assetBundleVariant:\x20
"""

ANDROID_PLUGIN_META = """fileFormatVersion: 2
guid: {guid}
PluginImporter:
  externalObjects: {{}}
  serializedVersion: 2
  iconMap: {{}}
  executionOrder: {{}}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
  - first:
      Any:\x20
    second:
      enabled: 0
      settings: {{}}
  - first:
      Android: Android
    second:
      enabled: 1
      settings:
        CPU: {cpu}
  userData:\x20
  assetBundleName:\x20
  assetBundleVariant:\x20
"""

# CPU names used by Unity's PluginImporter.
ANDROID_CPUS = {
    "arm64-v8a": "ARM64",
    "armeabi-v7a": "ARMv7",
    "x86": "x86",
    "x86_64": "x86_64",
}


def guid_for(relative: pathlib.Path) -> str:
    return hashlib.md5(relative.as_posix().encode("utf-8")).hexdigest()


def native_meta(relative: pathlib.Path, guid: str) -> str:
    parts = relative.parts
    if "Android" in parts:
        abi_dir = relative.parent.name
        cpu = ANDROID_CPUS.get(abi_dir)
        if cpu is None:
            raise SystemExit(f"unknown Android ABI directory: {relative}")
        return ANDROID_PLUGIN_META.format(guid=guid, cpu=cpu)

    if "Linux" in parts:
        return NATIVE_PLUGIN_META.format(
            guid=guid,
            editor_enabled=1,
            cpu="x86_64",
            editor_os_line="        OS: Linux\n",
            standalone="Linux64",
            standalone_enabled=1,
        )
    if "Windows" in parts:
        return NATIVE_PLUGIN_META.format(
            guid=guid,
            editor_enabled=1,
            cpu="x86_64",
            editor_os_line="        OS: Windows\n",
            standalone="Win64",
            standalone_enabled=1,
        )
    if "macOS" in parts:
        # build-native.sh makes a universal (arm64 + x86_64) dylib.
        return NATIVE_PLUGIN_META.format(
            guid=guid,
            editor_enabled=1,
            cpu="AnyCPU",
            editor_os_line="        OS: OSX\n",
            standalone="OSXUniversal",
            standalone_enabled=1,
        )
    if "iOS" in parts:
        return NATIVE_PLUGIN_META.format(
            guid=guid,
            editor_enabled=0,
            cpu="AnyCPU",
            editor_os_line="",
            standalone="",
            standalone_enabled=0,
        )
    raise SystemExit(f"cannot infer platform for native plugin: {relative}")


def meta_for(relative: pathlib.Path) -> str:
    guid = guid_for(relative)
    if relative.is_dir():
        return FOLDER_META.format(guid=guid)

    suffix = relative.suffix.lower()
    if suffix == ".dll" and "Plugins" not in relative.parts:
        return MANAGED_PLUGIN_META.format(guid=guid)
    if suffix in (".so", ".dll", ".dylib", ".a", ".bundle"):
        return native_meta(relative, guid)
    if suffix in (".md", ".txt", ".xml", ".asmdef", ".json", ".cginc", ".shader"):
        return TEXT_META.format(guid=guid)
    return DEFAULT_META.format(guid=guid)


def main() -> int:
    root = pathlib.Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else DEFAULT_ROOT
    if not root.is_dir():
        raise SystemExit(f"package root does not exist: {root}")

    written = 0
    for path in sorted(root.rglob("*")):
        relative = path.relative_to(root)
        if relative.name == "package.json" and len(relative.parts) == 1:
            continue
        if path.suffix == ".meta":
            continue

        meta_path = path.with_name(path.name + ".meta")
        meta_path.write_text(meta_for(relative), encoding="utf-8")
        written += 1

    print(f"wrote {written} .meta files under {root}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
