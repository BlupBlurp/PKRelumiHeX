#!/usr/bin/env python3
"""Generate Relumi Pokémon, item, ball and box sprites from the ReLumi assets.

Reads the Relumi personal table and the extracted game sprites under GameData/sprites,
resizes every Relumi Pokémon form (normal and shiny) to the PKHeX 68x56 frame, creates
a 32x32 Relumi icon for every item and a 20x20 Relumi sprite for every ball, and
registers everything in Resources.resx and Resources.Designer.cs under Relumi-only
resource names so vanilla saves keep their existing sprites. Also copies the 40 Relumi
box designs (box_pl_box_01_01..40) into PKHeX.Drawing.Misc as 576x486 wallpapers.

Run from the repo root:
    python3 tools/relumi_sprites.py
"""
import os
import re
import struct

from PIL import Image

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SPRITES_DIR = os.path.join(REPO_ROOT, "GameData", "sprites")
IMG_ROOT = os.path.join(REPO_ROOT, "PKHeX.Drawing.PokeSprite", "Resources", "img")
RESX_PATH = os.path.join(REPO_ROOT, "PKHeX.Drawing.PokeSprite", "Properties", "Resources.resx")
DESIGNER_PATH = os.path.join(REPO_ROOT, "PKHeX.Drawing.PokeSprite", "Properties", "Resources.Designer.cs")
PERSONAL_PATH = os.path.join(REPO_ROOT, "PKHeX.Core", "Resources", "byte", "personal", "personal_relumi")
MISC_IMG_ROOT = os.path.join(REPO_ROOT, "PKHeX.Drawing.Misc", "Resources", "img", "box", "relumi")
MISC_RESX_PATH = os.path.join(REPO_ROOT, "PKHeX.Drawing.Misc", "Properties", "Resources.resx")
MISC_DESIGNER_PATH = os.path.join(REPO_ROOT, "PKHeX.Drawing.Misc", "Properties", "Resources.Designer.cs")
BOX_DESIGN_COUNT = 40
BOX_SPRITE_SIZE = (576, 486)  # same size as the existing box_wpNNbdsp wallpapers

PERSONAL_SIZE = 0x44
MAX_SPECIES = 1025
MAX_ITEM = 2684
ITEM_SPRITE_SIZE = 32
# Forms that PKHeX always renders with the base species sprite (see SpriteName.cs).
DEFAULT_FORM_SPECIES = {414, 664, 665, 744, 778, 854, 855, 892, 982, 1012, 1013}
# Species that use a gendered sprite suffix in PKHeX (see SpriteName.cs).
GENDERED_SPECIES = {449, 450, 521, 592, 593, 668}
ALCREMIE = 869
ALCREMIE_SWEETS = 7
# Relumi ball IDs 1..26 use the same item IDs; 27..38 are Relumi-only balls.
RELUMI_BALL_ITEMS = {
    **{ball: ball for ball in range(1, 27)},
    27: 1710,  # Vintage Poké Ball
    28: 1711,  # Vintage Great Ball
    29: 1712,  # Vintage Ultra Ball
    30: 1713,  # Vintage Feather Ball
    31: 1746,  # Vintage Wing Ball
    32: 1747,  # Vintage Jet Ball
    33: 1748,  # Vintage Heavy Ball
    34: 1749,  # Vintage Leaden Ball
    35: 1750,  # Vintage Gigaton Ball
    36: 1771,  # Vintage Origin Ball
    37: 1305,  # Vintage GS Ball
    38: 1309,  # Clone Ball
}
BITMAP_TYPE = "System.Drawing.Bitmap, System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a"


def load_game_sprites():
    """Map game sprite base names (e.g. pm0150_03_20, item_1710) to their extracted PNG files."""
    result = {}
    for name in os.listdir(SPRITES_DIR):
        if not name.endswith(".png"):
            continue
        base = name.split("-CAB-")[0]
        result.setdefault(base, os.path.join(SPRITES_DIR, name))
    return result


def get_form_count(personal, species):
    """Read the Relumi form count for a species from the generated personal table."""
    return personal[species * PERSONAL_SIZE + 0x20]


def find_game_sprite(sprites, species, form, shiny, female=False, sweet=None):
    """Pick the game sprite for a species/form, preferring the matching gender variant."""
    prefix = f"pm{species:04d}_{form:02d}_"
    # Relumi game sprites use 2 = genderless, 0 = male, 1 = female; fall back if absent.
    order = ("1", "0", "2") if female else ("2", "0", "1")
    for sex in order:
        base = prefix + sex + ("1" if shiny else "0")
        if sweet is not None:
            base += f"_{sweet:02d}"
        if base in sprites:
            return sprites[base]
    raise ValueError(f"missing game sprite for species {species} form {form} shiny={shiny} female={female} sweet={sweet}")


def load_sparkle_mask(sprites):
    """Build the mask of the fixed shiny sparkle the game draws over every shiny sprite."""
    normal = Image.open(sprites["pm0906_00_00"]).convert("RGBA")
    shiny = Image.open(sprites["pm0906_00_01"]).convert("RGBA")
    mask = Image.new("L", (128, 128), 0)
    normal_px = normal.load()
    shiny_px = shiny.load()
    mask_px = mask.load()
    for y in range(24):
        for x in range(24):
            if normal_px[x, y][3] == 0 and shiny_px[x, y][3] > 0:
                mask_px[x, y] = 255
    return mask


def resize_pokemon_sprite(path, normal_path=None, sparkle_mask=None):
    """Scale a 128x128 game sprite to the 68x56 PKHeX frame, matching the upstream artwork sprites."""
    with Image.open(path) as source:
        image = source.convert("RGBA")
    if normal_path is not None and sparkle_mask is not None:
        # The game bakes a shiny sparkle into every shiny sprite; remove it because PKHeX layers its own.
        with Image.open(normal_path) as normal_source:
            image.paste(normal_source.convert("RGBA"), (0, 0), sparkle_mask)
    scaled = image.resize((55, 55), Image.LANCZOS)
    canvas = Image.new("RGBA", (68, 56), (0, 0, 0, 0))
    canvas.paste(scaled, (6, 1))
    return canvas


def resize_item_sprite(path, size):
    """Scale a 40x40 game item icon to the PKHeX item or ball sprite size."""
    with Image.open(path) as image:
        return image.convert("RGBA").resize((size, size), Image.LANCZOS)


def resize_box_sprite(path):
    """Scale a 596x505 game box design to the PKHeX box wallpaper size."""
    with Image.open(path) as image:
        return image.convert("RGBA").resize(BOX_SPRITE_SIZE, Image.LANCZOS)


def resource_filename(name):
    """Convert a resource name to the PKHeX file name convention (r_150_3 -> r_150-3.png)."""
    if name.startswith("ritem_"):
        return name + ".png"
    return name[:2] + name[2:].replace("_", "-") + ".png"


def resx_entry(name, relative_path):
    return (
        f'  <data name="{name}" type="System.Resources.ResXFileRef, System.Windows.Forms">\n'
        f'    <value>..\\Resources\\img\\{relative_path};{BITMAP_TYPE}</value>\n'
        f'  </data>\n'
    )


def designer_property(name):
    return (
        f'\n'
        f'        /// <summary>\n'
        f'        ///   Looks up a localized resource of type System.Drawing.Bitmap.\n'
        f'        /// </summary>\n'
        f'        public static System.Drawing.Bitmap {name} {{\n'
        f'            get {{\n'
        f'                object obj = ResourceManager.GetObject("{name}", resourceCulture);\n'
        f'                return ((System.Drawing.Bitmap)(obj));\n'
        f'            }}\n'
        f'        }}\n'
    )


def collect_pokemon_resources(personal):
    """Build the list of (resource name, species, form, shiny, female, sweet) PKHeX will look up for Relumi."""
    required = []
    for species in range(1, MAX_SPECIES + 1):
        forms = get_form_count(personal, species)
        for form in range(forms):
            if species == ALCREMIE:
                # SpriteName appends the sweet decoration index for every Alcremie form.
                for sweet in range(ALCREMIE_SWEETS):
                    name = f"r_{species}_{form}_{sweet}"
                    required.append((name, species, form, False, True, sweet))
                    required.append((name + "s", species, form, True, True, sweet))
                continue
            if species in DEFAULT_FORM_SPECIES and form != 0:
                continue
            name = f"r_{species}" + (f"_{form}" if form else "")
            if species == 25 and form == 8:
                name += "p"
            elif species == 133 and form == 1:
                name += "p"
            required.append((name, species, form, False, False, None))
            required.append((name + "s", species, form, True, False, None))
            if species in GENDERED_SPECIES:
                required.append((name + "f", species, form, False, True, None))
                required.append((name + "fs", species, form, True, True, None))
    return required


def main():
    personal = open(PERSONAL_PATH, "rb").read()
    sprites = load_game_sprites()
    sparkle_mask = load_sparkle_mask(sprites)
    resx = open(RESX_PATH, encoding="utf-8").read()
    existing = set(re.findall(r'<data name="([^"]+)"', resx))

    new_entries = []
    new_properties = []
    counts = []

    # Add the Relumi sprite set for every Pokémon form, normal and shiny.
    count = 0
    for name, species, form, shiny, female, sweet in collect_pokemon_resources(personal):
        if name in existing:
            continue
        source = find_game_sprite(sprites, species, form, shiny, female, sweet)
        normal = find_game_sprite(sprites, species, form, False, female, sweet) if shiny else None
        image = resize_pokemon_sprite(source, normal, sparkle_mask if shiny else None)
        folder = "Big Shiny Sprites" if shiny else "Big Pokemon Sprites"
        filename = resource_filename(name)
        output = os.path.join(IMG_ROOT, folder, filename)
        os.makedirs(os.path.dirname(output), exist_ok=True)
        image.save(output)
        new_entries.append(resx_entry(name, f"{folder}\\{filename}"))
        new_properties.append(name)
        existing.add(name)
        count += 1
    counts.append(("pokemon", count))

    # Relumi item icons for every item ID; these are used instead of the vanilla item sprites.
    count = 0
    for item in range(1, MAX_ITEM + 1):
        name = f"ritem_{item}"
        if name in existing:
            continue
        source = sprites[f"item_{item:04d}"]
        image = resize_item_sprite(source, ITEM_SPRITE_SIZE)
        filename = resource_filename(name)
        output = os.path.join(IMG_ROOT, "Big Items", filename)
        os.makedirs(os.path.dirname(output), exist_ok=True)
        image.save(output)
        new_entries.append(resx_entry(name, f"Big Items\\{filename}"))
        new_properties.append(name)
        existing.add(name)
        count += 1
    counts.append(("items", count))

    # Relumi ball sprites for every ball ID, including vanilla balls and Relumi IDs 27..38.
    count = 0
    for ball, item in RELUMI_BALL_ITEMS.items():
        name = f"_rball{ball}"
        if name in existing:
            continue
        source = sprites[f"item_{item:04d}"]
        image = resize_item_sprite(source, 20)
        filename = f"{name}.png"
        output = os.path.join(IMG_ROOT, "ball", filename)
        os.makedirs(os.path.dirname(output), exist_ok=True)
        image.save(output)
        new_entries.append(resx_entry(name, f"ball\\{filename}"))
        new_properties.append(name)
        existing.add(name)
        count += 1
    counts.append(("balls", count))

    # Add the Relumi box designs to PKHeX.Drawing.Misc for the 40 selectable wallpapers.
    misc_resx = open(MISC_RESX_PATH, encoding="utf-8").read()
    misc_existing = set(re.findall(r'<data name="([^"]+)"', misc_resx))
    misc_entries = []
    misc_properties = []
    count = 0
    for index in range(1, BOX_DESIGN_COUNT + 1):
        name = f"rbox_pl_box_01_{index:02d}"
        if name in misc_existing:
            continue
        source = sprites[f"box_pl_box_01_{index:02d}"]
        image = resize_box_sprite(source)
        filename = f"{name}.png"
        output = os.path.join(MISC_IMG_ROOT, filename)
        os.makedirs(os.path.dirname(output), exist_ok=True)
        image.save(output)
        misc_entries.append(resx_entry(name, f"box\\relumi\\{filename}"))
        misc_properties.append(name)
        misc_existing.add(name)
        count += 1
    counts.append(("box_designs", count))

    if misc_entries:
        if not misc_resx.endswith("</root>"):
            raise ValueError("unexpected Resources.resx ending")
        misc_resx = misc_resx[: -len("</root>")] + "".join(misc_entries) + "</root>"
        with open(MISC_RESX_PATH, "w", encoding="utf-8", newline="\n") as f:
            f.write(misc_resx)

        misc_designer = open(MISC_DESIGNER_PATH, encoding="utf-8").read()
        split = "    }\n}\n"
        index = misc_designer.rfind(split)
        if index < 0:
            raise ValueError("unexpected Resources.Designer.cs ending")
        misc_designer = misc_designer[:index] + "".join(designer_property(n) for n in misc_properties) + misc_designer[index:]
        with open(MISC_DESIGNER_PATH, "w", encoding="utf-8", newline="\n") as f:
            f.write(misc_designer)

    if new_entries:
        if not resx.endswith("</root>"):
            raise ValueError("unexpected Resources.resx ending")
        resx = resx[: -len("</root>")] + "".join(new_entries) + "</root>"
        with open(RESX_PATH, "w", encoding="utf-8", newline="\n") as f:
            f.write(resx)

        designer = open(DESIGNER_PATH, encoding="utf-8").read()
        split = "    }\n}\n"
        index = designer.rfind(split)
        if index < 0:
            raise ValueError("unexpected Resources.Designer.cs ending")
        designer = designer[:index] + "".join(designer_property(name) for name in new_properties) + designer[index:]
        with open(DESIGNER_PATH, "w", encoding="utf-8", newline="\n") as f:
            f.write(designer)

    print("added sprite resources: " + ", ".join(f"{kind}={n}" for kind, n in counts))


if __name__ == "__main__":
    main()
