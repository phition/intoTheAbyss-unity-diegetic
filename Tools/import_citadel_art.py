import os
import shutil
from pathlib import Path
from PIL import Image

SRC_ROOT = Path(r"I:\workshop\newProjectVive\public\assets")
DST_ROOT = Path(r"I:\workshop\newProjectVive\intoTheAbyss\Assets\_Project\Art\Citadel")

EXTERIOR_FILES = [
    ("citadel_9x16_mobile.jpg", "citadel_9x16_mobile.jpg"),
    ("citadel_9x16_mobile.mp4", "citadel_9x16_mobile.mp4"),
]

INTERIOR_JPGS = [
    "menu_tavern.jpg",
    "menu_forge.jpg",
    "menu_alchemy.jpg",
    "menu_market.jpg",
    "menu_infirmary.jpg",
    "menu_cemetery.jpg",
    "menu_barracks.jpg",
    "menu_quests.jpg",
    "menu_codex.jpg",
    "menu_explore.jpg",
    "menu_arena.jpg",
    "menu_storage.jpg",
]

INTERIOR_WEBPS = [
    ("menu_lumber_camp.webp", "menu_lumber_camp.jpg"),
    ("menu_quarry.webp", "menu_quarry.jpg"),
    ("menu_butchery.webp", "menu_butchery.jpg"),
    ("menu_cabin.webp", "menu_cabin.jpg"),
    ("menu_sanctuary.webp", "menu_sanctuary.jpg"),
]

NPCS = [
    "npc_vulcanus.png",
    "npc_alyssa.png",
    "npc_valkyria.png",
    "npc_lloyd.png",
    "npc_chief_advisor.png",
    "npc_ark_ai.png",
]

ICONS = [
    # Facility / building icons
    "bonfire.png", "lumberCamp.png", "quarry.png", "butchery.png", "cabin.png",
    "tavern.png", "blacksmith.png", "forge.png", "alchemy.png", "infirmary.png",
    "market.png", "storage.png", "sanctuary.png", "arenaGate.png", "arena.png",
    "quests.png", "codex.png", "anvil.png",
    # Resource icons
    "wood.png", "stone.png", "iron.png", "gold.png", "food.png", "ether.png",
    "herb.png", "bone.png", "leather.png", "coal.png", "silk.png", "crystal.png",
    "void_shard.png", "prefix_stone.png", "suffix_stone.png",
    "pure_prefix_stone.png", "pure_suffix_stone.png", "pure_mana_stone.png",
    "rift_anchor.png",
    # Forge / equipment preview icons
    "forge_t3_sword.png", "forge_t3_spear.png", "forge_t3_bow.png",
    "forge_t3_dagger.png", "forge_t3_gun.png", "forge_t3_staff.png",
    "forge_t3_plate_armor.png", "forge_t3_leather_armor.png", "forge_t3_robe.png",
    "forge_t3_ring.png", "forge_t3_amulet.png", "forge_t3_necklace.png",
    # Skill book preview icons
    "book_flame_cleave.png", "book_thunderbolt.png", "book_holy_blessing.png",
    "book_shadow_ambush.png", "book_abyssal_hex.png", "book_armageddon.png",
]


def ensure_dir(p: Path) -> None:
    p.mkdir(parents=True, exist_ok=True)


def main() -> None:
    ext_dir = DST_ROOT / "Exterior"
    int_dir = DST_ROOT / "Interiors"
    npc_dir = DST_ROOT / "Npcs"
    icon_dir = DST_ROOT / "Icons"
    for d in (ext_dir, int_dir, npc_dir, icon_dir):
        ensure_dir(d)

    copied = 0
    converted = 0
    missing = []

    for src_name, dst_name in EXTERIOR_FILES:
        src = SRC_ROOT / src_name
        if src.exists():
            shutil.copy2(src, ext_dir / dst_name)
            copied += 1
        else:
            missing.append(str(src))

    for name in INTERIOR_JPGS:
        src = SRC_ROOT / name
        if src.exists():
            shutil.copy2(src, int_dir / name)
            copied += 1
        else:
            missing.append(str(src))

    for src_name, dst_name in INTERIOR_WEBPS:
        src = SRC_ROOT / src_name
        if src.exists():
            with Image.open(src) as img:
                img.convert("RGB").save(int_dir / dst_name, "JPEG", quality=92)
            converted += 1
        else:
            missing.append(str(src))

    npc_src_root = SRC_ROOT / "custom_uploaded" / "npcs"
    for name in NPCS:
        src = npc_src_root / name
        if src.exists():
            shutil.copy2(src, npc_dir / name)
            copied += 1
        else:
            missing.append(str(src))

    icon_src_root = SRC_ROOT / "custom_uploaded" / "icons"
    for name in ICONS:
        src = icon_src_root / name
        if src.exists():
            shutil.copy2(src, icon_dir / name)
            copied += 1
        else:
            missing.append(str(src))

    print(f"Import complete: copied={copied}, converted_webp={converted}, missing={len(missing)}")
    if missing:
        print("Missing files:")
        for m in missing:
            print("  -", m)


if __name__ == "__main__":
    main()
