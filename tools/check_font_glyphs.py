#!/usr/bin/env python3
"""Scan all C# string literals under Assets/_Project/Scripts/** against ForgeChinese.otf cmap.

Usage:
  python3 tools/check_font_glyphs.py [--repo <repo_root>] [--fail-on-non-excluded]
"""
import argparse
import glob
import os
import re
import struct
import sys

EXCLUDED_HUD_BASENAMES = {
    "MinimalHudController.cs",
    "RelicTriggerPopupController.cs",
    "SwordInfoOverlay.cs",
    "DragonIntroDialogueController.cs",
}

FORBIDDEN_SYMBOL_GLYPHS = {
    0x25A1,  # □
    0x25A0,  # ■
    0x25A2,  # ▢
    0x26A0,  # ⚠
    0x2728,  # ✨
    0x2726,  # ✦
    0x25C6,  # ◆
    0x2605,  # ★
    0x25B6,  # ▶
    0x25C0,  # ◀
    0x25B2,  # ▲
    0x25BC,  # ▼
    0x2630,  # ☰
}


def load_otf_cmap(font_path: str) -> set:
    data = open(font_path, "rb").read()
    num_tables = struct.unpack(">H", data[4:6])[0]
    cmap_off = None
    for i in range(num_tables):
        off = 12 + i * 16
        tag = data[off : off + 4]
        t_off, _ = struct.unpack(">II", data[off + 8 : off + 16])
        if tag == b"cmap":
            cmap_off = t_off
            break
    if cmap_off is None:
        raise RuntimeError(f"No cmap table in {font_path}")
    supported = set()
    num_sub = struct.unpack(">H", data[cmap_off + 2 : cmap_off + 4])[0]
    for i in range(num_sub):
        so = cmap_off + 4 + i * 8
        _, _, rel = struct.unpack(">HHI", data[so : so + 8])
        sub = cmap_off + rel
        fmt = struct.unpack(">H", data[sub : sub + 2])[0]
        if fmt == 4:
            seg_count = struct.unpack(">H", data[sub + 6 : sub + 8])[0] // 2
            ends = struct.unpack(f">{seg_count}H", data[sub + 14 : sub + 14 + 2 * seg_count])
            starts = struct.unpack(
                f">{seg_count}H",
                data[sub + 16 + 2 * seg_count : sub + 16 + 4 * seg_count],
            )
            for st, en in zip(starts, ends):
                if st == 0xFFFF and en == 0xFFFF:
                    continue
                for cp in range(st, en + 1):
                    supported.add(cp)
        elif fmt == 12:
            n_groups = struct.unpack(">I", data[sub + 12 : sub + 16])[0]
            for g in range(n_groups):
                go = sub + 16 + g * 12
                st, en, _ = struct.unpack(">III", data[go : go + 12])
                for cp in range(st, en + 1):
                    supported.add(cp)
    return supported


def strip_line_comment_outside_strings(line: str) -> str:
    out = []
    in_str = False
    esc = False
    i = 0
    n = len(line)
    while i < n:
        ch = line[i]
        if in_str:
            out.append(ch)
            if esc:
                esc = False
            elif ch == "\\":
                esc = True
            elif ch == '"':
                in_str = False
            i += 1
        else:
            if ch == "/" and i + 1 < n and line[i + 1] == "/":
                break
            if ch == '"':
                in_str = True
            out.append(ch)
            i += 1
    return "".join(out)


def classify_file(rel_path: str) -> str:
    norm = rel_path.replace("\\", "/")
    base = os.path.basename(norm)
    if "/Scripts/Multiplayer/" in norm:
        return "multiplayer"
    if base in EXCLUDED_HUD_BASENAMES:
        return "hud_excluded"
    if "/Scripts/Editor/" in norm:
        return "editor"
    return "runtime"


def decode_cs_escapes(lit: str) -> str:
    # Handle \uXXXX escapes inside C# string literals
    def repl_u(m):
        return chr(int(m.group(1), 16))
    lit = re.sub(r"\\u([0-9a-fA-F]{4})", repl_u, lit)
    return lit


def scan_repo(repo_root: str):
    font_path = os.path.join(
        repo_root, "unity-project/Assets/_Project/Resources/Fonts/ForgeChinese.otf"
    )
    supported = load_otf_cmap(font_path)
    scripts_root = os.path.join(repo_root, "unity-project/Assets/_Project/Scripts")
    str_re = re.compile(r'"((?:[^"\\]|\\.)*)"')

    hits = {"runtime": [], "editor": [], "hud_excluded": [], "multiplayer": []}
    for path in sorted(glob.glob(os.path.join(scripts_root, "**", "*.cs"), recursive=True)):
        rel = os.path.relpath(path, repo_root).replace("\\", "/")
        cat = classify_file(rel)
        in_block_comment = False
        with open(path, "r", encoding="utf-8") as f:
            for lineno, raw in enumerate(f, 1):
                line = raw
                if in_block_comment:
                    end_idx = line.find("*/")
                    if end_idx >= 0:
                        line = line[end_idx + 2 :]
                        in_block_comment = False
                    else:
                        continue
                while "/*" in line:
                    s_idx = line.find("/*")
                    e_idx = line.find("*/", s_idx + 2)
                    if e_idx >= 0:
                        line = line[:s_idx] + line[e_idx + 2 :]
                    else:
                        line = line[:s_idx]
                        in_block_comment = True
                        break
                code = strip_line_comment_outside_strings(line)
                for m in str_re.finditer(code):
                    lit = decode_cs_escapes(m.group(1))
                    missing = []
                    for ch in lit:
                        cp = ord(ch)
                        if cp < 0x20:
                            continue
                        if cp not in supported:
                            missing.append(f"{ch!r}(U+{cp:04X})")
                    if missing:
                        hits[cat].append((rel, lineno, sorted(set(missing)), m.group(1)[:100]))
    return len(supported), hits


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", default=os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    ap.add_argument("--fail-on-non-excluded", action="store_true")
    args = ap.parse_args()

    cmap_count, hits = scan_repo(args.repo)
    print(f"ForgeChinese.otf cmap codepoints: {cmap_count}")
    for cat, label in [
        ("runtime", "Non-excluded runtime scripts (must be 0)"),
        ("editor", "Editor scripts (report / review)"),
        ("hud_excluded", "Excluded HUD files (交互设计大王 U-11, not touched)"),
        ("multiplayer", "Excluded Scripts/Multiplayer (not touched)"),
    ]:
        print(f"\n=== {label}: {len(hits[cat])} hit(s) ===")
        for rel, ln, miss, snip in hits[cat]:
            print(f"  {rel}:{ln}: {', '.join(miss)} | {snip!r}")

    if args.fail_on_non_excluded and hits["runtime"]:
        sys.exit(1)


if __name__ == "__main__":
    main()
