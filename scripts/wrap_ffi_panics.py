#!/usr/bin/env python3
"""One-off: wrap every exported extern "C" fn in a panic firewall."""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent

FILES = [
    *sorted((ROOT / "src/ffi").glob("*.rs")),
    *sorted((ROOT / "src/ffi/point_def").glob("*.rs")),
]

EXTERN_RE = re.compile(r"^pub (?:unsafe )?extern \"C\" fn (\w+)\s*\(", re.MULTILINE)


def find_body_open(text: str, start: int) -> int:
    i = start
    while i < len(text):
        c = text[i]
        if c == "{":
            return i
        if c in "\"'":
            # skip a string/char literal (rough but signatures have no strings)
            i += 1
            while i < len(text):
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == c:
                    break
                i += 1
        i += 1
    raise ValueError("no body")


def find_body_close(text: str, open_idx: int) -> int:
    depth = 0
    i = open_idx
    while i < len(text):
        c = text[i]
        if c == "/" and i + 1 < len(text):
            n = text[i + 1]
            if n == "/":
                j = text.find("\n", i)
                i = len(text) if j == -1 else j
                continue
            if n == "*":
                j = text.find("*/", i + 2)
                i = len(text) if j == -1 else j + 2
                continue
        if c == "r" and i + 1 < len(text) and text[i + 1] in "#\"":
            # raw string r"..." / r#"..."#
            m = re.match(r'r(#*)"', text[i:])
            if m:
                hashes = m.group(1)
                end = text.find('"' + hashes, i + m.end())
                i = len(text) if end == -1 else end + 1 + len(hashes)
                continue
        if c in "\"'":
            i += 1
            while i < len(text):
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == c:
                    break
                i += 1
            i += 1
            continue
        if c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return i
        i += 1
    raise ValueError("unbalanced braces")


def default_for(ret: str, name: str) -> str:
    ret = " ".join(ret.split())
    if ret == "" or ret == "()":
        return "()"
    if ret.startswith("*mut "):
        return "std::ptr::null_mut()"
    if ret.startswith("*const "):
        return "std::ptr::null()"
    if ret == "bool":
        return "false"
    if ret == "usize":
        return "0usize"
    if ret == "i32":
        return "0i32"
    if ret == "u32":
        return "0u32"
    if ret == "f32":
        return "0.0f32"
    if ret == "Functions":
        return "Functions::EaseLinear"
    if ret == "WrapBaseValueType":
        return "WrapBaseValueType::Unknown"
    if ret == "PropertyNames":
        return "PropertyNames::UnknownPropertyName"
    if ret == "TrackKeyFFI":
        return "TrackKeyFFI::null()"
    if ret == "CEventId":
        return "CEventId::invalid()"
    # Every remaining return type is a plain #[repr(C)] value type, for which
    # all-zero is a valid bit pattern (enums used here have a 0 variant).
    return "unsafe { std::mem::zeroed() }"


def transform(path: Path) -> int:
    text = path.read_text()
    edits = []
    for match in EXTERN_RE.finditer(text):
        name = match.group(1)
        fn_start = match.start()
        body_open = find_body_open(text, match.end())
        body_close = find_body_close(text, body_open)
        # Return type is between the last ')' before the body and '->', if any.
        sig_tail = text[match.end():body_open]
        arrow = sig_tail.rfind("->")
        ret = sig_tail[arrow + 2:].strip() if arrow != -1 else ""
        default = default_for(ret, name)
        header = (
            "\n    // Panic firewall: a Rust panic must never unwind into the host.\n"
            "    crate::ffi::guard::catch(\n"
            f"        "{name}",\n"
            f"        {default},\n"
            "        || {"
        )
        edits.append((body_open + 1, body_open + 1, header))
        edits.append((body_close, body_close, "\n    })"))
        print(f"{path.relative_to(ROOT)}: {name} -> {ret or '()'}")
    if not edits:
        return 0
    edits.sort(key=lambda e: e[0], reverse=True)
    for start, end, ins in edits:
        text = text[:start] + ins + text[end:]
    path.write_text(text)
    return len(edits)


total = 0
for f in FILES:
    if f.name in {"guard.rs", "mod.rs"}:
        continue
    total += transform(f)
print(f"wrapped {total} functions")
