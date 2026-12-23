"""Selective Phase 0 asset migrator (zero .webp duplicates).
Copies native Unity-supported assets (.png, .jpg, .mp4, .wav, .ogg) from public/assets/
into intoTheAbyss/Assets/_Project/ keeping footprint lean for < 350MB runtime memory.
"""
from pathlib import Path
import shutil

SRC = Path(r"I:\workshop\newProjectVive\public\assets")
DST = Path(r"I:\workshop\newProjectVive\intoTheAbyss\Assets\_Project")

CHIP_ICON_KEYS = [
    # Resources & stones
    "wood", "food", "stone", "coal", "ether", "iron", "leather", "herb", "silk", "bone",
    "gold", "crystal", "void_shard", "dark_essence",
    "prefix_stone", "suffix_stone", "pure_prefix_stone", "pure_suffix_stone", "pure_mana_stone",
    # Supplies (base + enhanced)
    "torch", "enhanced_torch", "dungeon_food", "enhanced_food", "pickaxe", "enhanced_pickaxe",
    "bandage", "enhanced_bandage", "holy_water", "enhanced_holy_water", "key", "enhanced_key",
    "rift_anchor", "enhanced_rift_anchor",
    # Catalysts
    "compass", "blood_contract", "dimensional_whistle", "golden_toad",
    # Relics 1..10
    "relic_floor_1", "relic_floor_2", "relic_floor_3", "relic_floor_4", "relic_floor_5",
    "relic_floor_6", "relic_floor_7", "relic_floor_8", "relic_floor_9", "relic_floor_10",
    # UI / combat / facility chips
    "shield", "sword", "anvil", "bonfire", "tavern", "blacksmith", "forge", "alchemy",
    "infirmary", "market", "storage", "sanctuary", "arena", "arenaGate", "quests", "codex",
    "cemetery", "barracks", "lumberCamp", "quarry", "butchery", "cabin",
]


def copy_if_needed(src: Path, dst: Path) -> bool:
    if not src.exists():
        return False
    dst.parent.mkdir(parents=True, exist_ok=True)
    if dst.exists() and dst.stat().st_size == src.stat().st_size:
        return False
    shutil.copy2(src, dst)
    return True


def main() -> None:
    copied = 0
    skipped = 0
    total_bytes = 0

    def track(src: Path, dst: Path) -> None:
        nonlocal copied, skipped, total_bytes
        if not src.exists():
            return
        if copy_if_needed(src, dst):
            copied += 1
        else:
            skipped += 1
        total_bytes += dst.stat().st_size

    # 1. Exterior bonfire video + still
    for name in ("citadel_bonfire.jpg", "citadel_bonfire.mp4"):
        track(SRC / name, DST / "Art" / "Citadel" / "Exterior" / name)

    # 2. All 13 NPC transparent PNGs
    for src_file in sorted((SRC / "custom_uploaded" / "npcs").glob("*.png")):
        track(src_file, DST / "Art" / "Citadel" / "Npcs" / src_file.name)

    # 3. Boss floor videos 1..9 & stills 1..10 + void_overlord
    for i in range(1, 11):
        track(SRC / f"boss_floor_{i}.jpg", DST / "Art" / "Bosses" / f"boss_floor_{i}.jpg")
        if i <= 9:
            track(SRC / f"boss_floor_{i}.mp4", DST / "Art" / "Bosses" / f"boss_floor_{i}.mp4")
    for extra in ("void_overlord.jpg", "monster_void_beast.jpg", "monster_void_stalker.jpg"):
        track(SRC / extra, DST / "Art" / "Bosses" / extra)

    # 4. Endgame Faction War star map
    track(SRC / "faction_war_star_map.jpg", DST / "Art" / "Endgame" / "faction_war_star_map.jpg")

    # 5. All 46 VFX transparent PNGs
    for src_file in sorted((SRC / "custom_uploaded" / "vfx").glob("*.png")):
        track(src_file, DST / "Art" / "VFX" / src_file.name)

    # 6. Inline TMP chip icons (.png only)
    icons_src = SRC / "custom_uploaded" / "icons"
    chip_dst = DST / "Art" / "Icons" / "Chips"
    chip_dst.mkdir(parents=True, exist_ok=True)
    chip_count = 0
    for key in CHIP_ICON_KEYS:
        src_file = icons_src / f"{key}.png"
        if src_file.exists():
            track(src_file, chip_dst / f"{key}.png")
            chip_count += 1

    # 7. Native SFX (.wav / .ogg)
    sfx_src = SRC / "custom_uploaded" / "sfx"
    sfx_dst = DST / "Audio" / "SFX"
    sfx_dst.mkdir(parents=True, exist_ok=True)
    sfx_count = 0
    for src_file in sorted(sfx_src.iterdir()):
        if src_file.suffix.lower() in (".wav", ".ogg"):
            track(src_file, sfx_dst / src_file.name)
            sfx_count += 1

    mb = total_bytes / (1024 * 1024)
    print(f"Phase 0 selective migration done: copied={copied}, skipped={skipped}, tracked_size={mb:.2f} MB, chip_icons={chip_count}, sfx={sfx_count}")


if __name__ == "__main__":
    main()
