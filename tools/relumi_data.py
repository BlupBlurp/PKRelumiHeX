#!/usr/bin/env python3
"""Generate Relumi data resources for PKHeX.Core from the ReLumi game assets.

Reads the Unity YAML assets from Romhack_Unity and the ball table from the
ReIlluminated exefs, and writes:
  Resources/byte/personal/personal_relumi            (1489 x 0x44 personal entries)
  Resources/byte/moves/relumi_move_pp                (921 base PP bytes)
  Resources/byte/learnsets/relumi_lvlmove            (1489 level-up learnsets from WazaOboeTable)
  Resources/byte/items/relumi_item_pockets           (2685 fld_pocket bytes)
  Resources/byte/items/relumi_held_items             (u16 LE IDs of type == 2 items)
  Resources/text/items/text_Items_relumi_en.txt      (2685 English item names)
  Resources/text/other/en/text_RelumiForms_en.txt    (1489 form names, indexed by personal entry id)
  Resources/text/other/en/text_RelumiBalls_en.txt    (39 ball names, indexed by ball ID)
  Resources/text/other/en/text_RelumiAbilityOverrides_en.txt (differing English ability names, id|name)

Run from the repo root:
    python3 tools/relumi_data.py
"""
import argparse
import os
import re
import struct

DEFAULT_ROMHACK = "/mnt/SATA_SSD/Projects/BDSP_Mods/ReLumi/Romhack_Unity"
DEFAULT_EXEFS = "/mnt/SATA_SSD/Projects/BDSP_Mods/Exefs/ReIlluminated_ExeFS"
REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

PERSONAL_SIZE = 0x44
PERSONAL_COUNT = 1489
MAX_SPECIES = 1025
MOVE_COUNT = 921
ITEM_COUNT = 2685
BALL_COUNT = 39
ABILITY_COUNT = 320


def parse_yaml_ints(path, list_key, first_field):
    """Parse a Unity YAML list of flat integer records; first_field starts each record."""
    entries = []
    current = None
    in_list = False
    first_re = re.compile(rf"^  - {first_field}: (-?\d+)$")
    field_re = re.compile(r"^    (\w+): (-?\d+)$")
    with open(path, encoding="utf-8-sig") as f:
        for line in f:
            line = line.rstrip("\r\n")
            if not in_list:
                if line == f"  {list_key}:":
                    in_list = True
                continue
            m = first_re.match(line)
            if m:
                current = {first_field: int(m.group(1))}
                entries.append(current)
                continue
            m = field_re.match(line)
            if m and current is not None:
                current[m.group(1)] = int(m.group(2))
            elif current is not None and re.match(r"^  \w+:", line):
                break  # next top-level list in the asset
    return entries


def parse_wazaoboe(path):
    """Parse WazaOboeTable level-up move lists; each entry stores [level, move] pairs."""
    entries = {}
    order = []
    in_section = False
    in_ar = False
    current_id = None
    with open(path, encoding="utf-8-sig") as f:
        for line in f:
            line = line.rstrip("\r\n")
            if not in_section:
                if line == "  WazaOboe:":
                    in_section = True
                continue
            m = re.match(r"^  - id: (-?\d+)$", line)
            if m:
                current_id = int(m.group(1))
                entries[current_id] = []
                order.append(current_id)
                in_ar = False
                continue
            if current_id is None:
                continue
            if line == "    ar: []":
                in_ar = False
            elif line == "    ar:":
                in_ar = True
            else:
                m = re.match(r"^    - (-?\d+)$", line)
                if m and in_ar:
                    entries[current_id].append(int(m.group(1)))
                elif re.match(r"^  \w+:", line):
                    break  # next top-level list in the asset
    return order, entries


def build_learnsets(order, entries):
    """Pack Relumi level-up learnsets in personal-entry order."""
    if order != list(range(PERSONAL_COUNT)):
        raise ValueError("WazaOboeTable entries are not 0..1488 in order")
    out = bytearray(struct.pack("<H", PERSONAL_COUNT))
    for i in order:
        raw = entries[i]
        if len(raw) % 2:
            raise ValueError(f"WazaOboe entry {i} has an odd value count")
        pairs = [(raw[p], raw[p + 1]) for p in range(0, len(raw), 2)]
        if any(not (0 <= lv <= 255) for lv, _ in pairs):
            raise ValueError(f"WazaOboe entry {i} has invalid level values")
        if any(not (0 <= mv < MOVE_COUNT) for _, mv in pairs):
            raise ValueError(f"WazaOboe entry {i} has an unknown move")
        # Some ReLumi entries are not ordered by level; stable-sort so Learnset lookups can stop early.
        pairs.sort(key=lambda pair: pair[0])
        levels = [lv for lv, _ in pairs]
        moves = [mv for _, mv in pairs]
        out += struct.pack("<H", len(moves))
        out += b"".join(struct.pack("<H", mv) for mv in moves)
        out += bytes(levels)
    return bytes(out)


def parse_labels(path):
    """Parse message labels into (labelName, text); word entries are concatenated."""
    entries = []
    current = None
    name_re = re.compile(r"^    labelName: (.+)$")
    with open(path, encoding="utf-8-sig") as f:
        for line in f:
            line = line.rstrip("\r\n")
            m = name_re.match(line)
            if m:
                current = [m.group(1), ""]
                entries.append(current)
            elif current is not None and line.startswith("      str:"):
                rest = line[len("      str:"):]
                if rest.startswith(" "):
                    rest = rest[1:]
                current[1] += rest
    return [(name, unquote_yaml(text)) for name, text in entries]


def unquote_yaml(text):
    """Strip YAML single quotes around values that contain a colon."""
    if len(text) >= 2 and text[0] == "'" and text[-1] == "'":
        return text[1:-1].replace("''", "'")
    return text


def write_bytes(rel_path, data):
    path = os.path.join(REPO_ROOT, "PKHeX.Core", "Resources", rel_path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(data)
    print(f"wrote {rel_path} ({len(data)} bytes)")


def write_lines(rel_path, lines):
    path = os.path.join(REPO_ROOT, "PKHeX.Core", "Resources", rel_path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines))  # no trailing newline: loader splits on \n
    print(f"wrote {rel_path} ({len(lines)} lines)")


def build_personal(entries):
    """Pack the Relumi PersonalTable entries into the 0x44 PersonalInfo8BDSP layout."""
    if len(entries) != PERSONAL_COUNT:
        raise ValueError(f"expected {PERSONAL_COUNT} personal entries, got {len(entries)}")
    buf = bytearray(PERSONAL_COUNT * PERSONAL_SIZE)
    fields = [
        "valid_flag", "id", "monsno", "form_index", "form_max", "color", "gra_no",
        "basic_hp", "basic_atk", "basic_def", "basic_agi", "basic_spatk", "basic_spdef",
        "type1", "type2", "get_rate", "rank", "exp_value", "item1", "item2", "item3",
        "sex", "egg_birth", "initial_friendship", "egg_group1", "egg_group2", "grow",
        "tokusei1", "tokusei2", "tokusei3", "give_exp", "height", "weight",
        "chihou_zukan_no", "machine1", "machine2", "machine3", "machine4",
        "hiden_machine", "egg_monsno", "egg_formno",
    ]
    for e in entries:
        missing = [name for name in fields if name not in e]
        if missing:
            raise ValueError(f"entry {e.get('id')} missing fields {missing}")
        i = e["id"]
        if not (0 <= i < PERSONAL_COUNT):
            raise ValueError(f"entry id out of range: {i}")
        o = i * PERSONAL_SIZE
        if i <= MAX_SPECIES:
            if e["monsno"] != i or (i != 0 and e["form_max"] < 1):
                raise ValueError(f"base entry {i} has unexpected monsno/form_max")
        else:
            form = i - e["form_index"] + 1
            base = entries[e["monsno"]]
            if form < 1 or form >= e["form_max"] or base["form_index"] != e["form_index"]:
                raise ValueError(f"form entry {i} inconsistent with form_index/form_max")
        buf[o + 0x00] = e["basic_hp"]
        buf[o + 0x01] = e["basic_atk"]
        buf[o + 0x02] = e["basic_def"]
        buf[o + 0x03] = e["basic_agi"]
        buf[o + 0x04] = e["basic_spatk"]
        buf[o + 0x05] = e["basic_spdef"]
        buf[o + 0x06] = e["type1"]
        buf[o + 0x07] = e["type2"]
        buf[o + 0x08] = e["get_rate"]
        buf[o + 0x09] = e["rank"]
        struct.pack_into("<H", buf, o + 0x0A, e["exp_value"])  # packed EV yield
        struct.pack_into("<hhh", buf, o + 0x0C, e["item1"], e["item2"], e["item3"])
        buf[o + 0x12] = e["sex"]
        buf[o + 0x13] = e["egg_birth"]
        buf[o + 0x14] = e["initial_friendship"]
        buf[o + 0x15] = e["grow"]
        buf[o + 0x16] = e["egg_group1"]
        buf[o + 0x17] = e["egg_group2"]
        struct.pack_into("<HHH", buf, o + 0x18, e["tokusei1"], e["tokusei2"], e["tokusei3"])
        struct.pack_into("<H", buf, o + 0x1E, e["form_index"])
        buf[o + 0x20] = e["form_max"]
        buf[o + 0x21] = (e["color"] & 0x3F) | (0x40 if e["valid_flag"] else 0)
        struct.pack_into("<HHH", buf, o + 0x22, e["give_exp"], e["height"], e["weight"])
        struct.pack_into(
            "<IIIII", buf, o + 0x28,
            e["machine1"], e["machine2"], e["machine3"], e["machine4"], e["hiden_machine"],
        )
        struct.pack_into(
            "<HHHH", buf, o + 0x3C,
            e["monsno"], e["egg_monsno"], e["egg_formno"], e["chihou_zukan_no"],
        )
    return bytes(buf)


def build_forms(entries, form_labels):
    """Index the ZKN_FORM labels by personal entry id (form 0 = species entry)."""
    names = {name: text for name, text in form_labels}
    if len(names) != PERSONAL_COUNT:
        raise ValueError(f"expected {PERSONAL_COUNT} form labels, got {len(names)}")
    lines = []
    used = set()
    for e in entries:
        i = e["id"]
        form = 0 if i <= MAX_SPECIES else i - e["form_index"] + 1
        label = f"ZKN_FORM_{e['monsno']:03d}_{form:03d}"
        if label not in names:
            raise ValueError(f"missing form label {label} for entry {i}")
        used.add(label)
        lines.append(names[label])
    if used != set(names):
        raise ValueError(f"unused form labels: {len(set(names) - used)}")
    if lines[0] != "" or any(not name for name in lines[1:]):
        raise ValueError("unexpected empty form name besides index 0")
    return lines


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--romhack", default=DEFAULT_ROMHACK)
    ap.add_argument("--exefs", default=DEFAULT_EXEFS)
    args = ap.parse_args()

    pml = os.path.join(args.romhack, "Assets", "pml", "data")
    msbt = os.path.join(args.romhack, "Assets", "format_msbt", "en", "english")

    personal = parse_yaml_ints(os.path.join(pml, "PersonalTable.asset"), "Personal", "valid_flag")
    write_bytes("byte/personal/personal_relumi", build_personal(personal))

    form_labels = parse_labels(os.path.join(msbt, "english_ss_zkn_form.asset"))
    write_lines("text/other/en/text_RelumiForms_en.txt", build_forms(personal, form_labels))

    waza = parse_yaml_ints(os.path.join(pml, "WazaTable.asset"), "Waza", "wazaNo")
    if len(waza) != MOVE_COUNT or [w["wazaNo"] for w in waza] != list(range(MOVE_COUNT)):
        raise ValueError("WazaTable entries are not 0..920 in order")
    pp = bytes(w["basePP"] for w in waza)
    if max(pp) > 255:
        raise ValueError("basePP exceeds a byte")
    write_bytes("byte/moves/relumi_move_pp", pp)

    learn_order, learn_entries = parse_wazaoboe(os.path.join(pml, "WazaOboeTable.asset"))
    write_bytes("byte/learnsets/relumi_lvlmove", build_learnsets(learn_order, learn_entries))

    items = parse_yaml_ints(os.path.join(pml, "ItemTable.asset"), "Item", "no")
    if len(items) != ITEM_COUNT or [e["no"] for e in items] != list(range(ITEM_COUNT)):
        raise ValueError("ItemTable entries are not 0..2684 in order")
    pockets = bytes(e["fld_pocket"] for e in items)
    if any(p == 0xFF for p in pockets):
        raise ValueError("missing fld_pocket value")
    write_bytes("byte/items/relumi_item_pockets", pockets)
    held = [e["no"] for e in items if e["type"] == 2]
    write_bytes("byte/items/relumi_held_items", b"".join(struct.pack("<H", i) for i in held))
    print(f"held items: {len(held)}")

    item_labels = parse_labels(os.path.join(msbt, "english_ss_itemname.asset"))
    if len(item_labels) != ITEM_COUNT:
        raise ValueError(f"expected {ITEM_COUNT} item names, got {len(item_labels)}")
    for i, (label, _) in enumerate(item_labels):
        if label != f"ITEMNAME_{i:03d}":
            raise ValueError(f"item label {i} is {label}")
    write_lines("text/items/text_Items_relumi_en.txt", [text for _, text in item_labels])

    # Ability names only need overrides where the Relumi table differs from upstream.
    ability_labels = parse_labels(os.path.join(msbt, "english_ss_tokusei.asset"))
    if len(ability_labels) != ABILITY_COUNT:
        raise ValueError(f"expected {ABILITY_COUNT} ability names, got {len(ability_labels)}")
    upstream_path = os.path.join(REPO_ROOT, "PKHeX.Core", "Resources", "text", "other", "en", "text_Abilities_en.txt")
    with open(upstream_path, encoding="utf-8") as f:
        upstream = [line.rstrip("\r\n") for line in f]
    overrides = []
    for i, (label, text) in enumerate(ability_labels):
        if label != f"TOKUSEI_{i:03d}":
            raise ValueError(f"ability label {i} is {label}")
        if "|" in text:
            raise ValueError(f"ability name contains separator: {text}")
        if i >= len(upstream) or text != upstream[i]:
            overrides.append(f"{i}|{text}")
    write_lines("text/other/en/text_RelumiAbilityOverrides_en.txt", overrides)

    # Ball names come from the exefs header table (BALLS[], IDs 0..38).
    balls_h = os.path.join(args.exefs, "src", "mod", "data", "balls.h")
    with open(balls_h, encoding="utf-8-sig") as f:
        header = f.read()
    block = re.search(r"BALLS\[\]\s*=\s*\{(.*?)\};", header, re.S)
    if not block:
        raise ValueError("BALLS[] not found in balls.h")
    balls = [m.group(1).replace('\\"', '"').replace("\\\\", "\\")
             for m in re.finditer(r'"((?:[^"\\]|\\.)*)"', block.group(1))]
    if len(balls) != BALL_COUNT:
        raise ValueError(f"expected {BALL_COUNT} ball names, got {len(balls)}")
    write_lines("text/other/en/text_RelumiBalls_en.txt", balls)

    print("done")


if __name__ == "__main__":
    main()
