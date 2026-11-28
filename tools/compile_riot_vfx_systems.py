"""
STEP-06C.4: Data-Driven Riot VFX System Compiler
Reads authentic VfxSystemDefinitionData directly from Riot skin0.bin.json + local WAD linked .bin files
for Yasuo, Lee Sin (ASU), and Zed (+ Summoners, Turret, Minions), extracts ALL referenced authentic .tex
and .scb meshes (100u = 1m, +Y up, Unity left-handed), packs <= 2 2048x2048 Atlases, and compiles:
  - client/MobaClient/Assets/Resources/VFX/riot_vfx_atlas_a.bytes (+ _b.bytes if needed)
  - client/MobaClient/Assets/Resources/VFX/riot_vfx_manifest.json
  - client/MobaClient/Assets/Resources/VFX/riot_vfx_meshes.bytes
  - client/MobaClient/Assets/Resources/VFX/riot_vfx_systems.json
  - artifacts/review/STEP-06C4-RIOT-EMITTER/emitter_mapping.md
"""

import io
import json
import math
import os
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image

REPO_ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(REPO_ROOT / "tools" / "lolextract"))
sys.path.insert(0, str(REPO_ROOT / "tools"))

import fetch_riot_assets as fra  # noqa: E402
import import_riot_assets as ira  # noqa: E402

RES_VFX_DIR = REPO_ROOT / "client" / "MobaClient" / "Assets" / "Resources" / "VFX"
RAW_VFX_DIR = REPO_ROOT / "tools" / "vfx_riot_raw"
COMPILED_TEX_DIR = RAW_VFX_DIR / "compiled_textures"
COMPILED_MESH_DIR = RAW_VFX_DIR / "compiled_meshes"
REVIEW_DIR = REPO_ROOT / "artifacts" / "review" / "STEP-06C4-RIOT-EMITTER"

WAD_GROUPS = {
    "yasuo": [
        fra.LOL_FINAL_DIR / "Champions" / "Yasuo.wad.client",
        fra.LOL_FINAL_DIR / "Common.wad.client",
        fra.LOL_FINAL_DIR / "Maps" / "Shipping" / "Map11.wad.client",
    ],
    "leesin": [
        fra.LOL_FINAL_DIR / "Champions" / "LeeSin.wad.client",
        fra.LOL_FINAL_DIR / "Common.wad.client",
        fra.LOL_FINAL_DIR / "Maps" / "Shipping" / "Map11.wad.client",
    ],
    "zed": [
        fra.LOL_FINAL_DIR / "Champions" / "Zed.wad.client",
        fra.LOL_FINAL_DIR / "Common.wad.client",
        fra.LOL_FINAL_DIR / "Maps" / "Shipping" / "Map11.wad.client",
    ],
    "shared": [
        fra.LOL_FINAL_DIR / "Common.wad.client",
        fra.LOL_FINAL_DIR / "Maps" / "Shipping" / "Map11.wad.client",
        fra.LOL_FINAL_DIR / "Champions" / "Yasuo.wad.client",
        fra.LOL_FINAL_DIR / "Champions" / "LeeSin.wad.client",
        fra.LOL_FINAL_DIR / "Champions" / "Zed.wad.client",
    ],
}


# =============================================================================
# 1. LOAD REAL VfxSystemDefinitionData FROM skin0.bin.json + LOCAL WAD __linked
# =============================================================================

def load_all_riot_vfx_systems() -> dict[str, dict]:
    """Load real VfxSystemDefinitionData dicts keyed by lowercase particleName."""
    systems: dict[str, dict] = {}

    def scan(obj, src_tag: str):
        if isinstance(obj, dict):
            for k, v in obj.items():
                if isinstance(v, dict) and (
                    v.get("__type") == "VfxSystemDefinitionData"
                    or "complexEmitterDefinitionData" in v
                    or "simpleEmitterDefinitionData" in v
                ):
                    pname = v.get("particleName") or str(k)
                    v_copy = dict(v)
                    v_copy["_sourceTag"] = src_tag
                    v_copy["_particleName"] = pname
                    systems[pname.lower()] = v_copy

    for champ in ("yasuo", "leesin", "zed"):
        cjson = REPO_ROOT / "tools" / ".cache" / f"data__characters__{champ}__skins__skin0.bin.json"
        wad = fra.LOL_FINAL_DIR / "Champions" / f"{'LeeSin' if champ == 'leesin' else champ.capitalize()}.wad.client"
        if cjson.exists():
            data = json.loads(cjson.read_text(encoding="utf-8"))
            scan(data, f"{champ}_skin0.bin.json")
            for lp in data.get("__linked", []) or []:
                if not isinstance(lp, str):
                    continue
                raw = fra.read_from_local_wads(lp.lower(), [wad])
                if raw:
                    parsed = fra.parse_ritobin_bytes(raw)
                    scan(parsed, f"{champ}_linked:{os.path.basename(lp)}")

    # STEP-06D: Also load Map11 environment & minion/brazier VfxSystemDefinitionData directly from Map11.wad.client
    map11_wads = [
        fra.LOL_FINAL_DIR / "Maps" / "Shipping" / "Map11.wad.client",
        fra.LOL_FINAL_DIR / "Maps" / "Shipping" / "Common.wad.client",
    ]
    for bin_rel in (
        "data/maps/mapgeometry/map11/base_srx.materials.bin",
        "data/maps/shipping/map11/map11.bin",
    ):
        raw = fra.read_from_local_wads(bin_rel, map11_wads)
        if raw:
            parsed = fra.parse_ritobin_bytes(raw)
            scan(parsed, f"map11:{os.path.basename(bin_rel)}")
    return systems


def extract_emitter_fields(e: dict) -> dict:
    """Extract normalized Riot emitter fields from raw VfxEmitterDefinitionData."""
    tex = e.get("texture") or e.get("textureName") or ""
    mesh = ""
    ptype = ""
    prim = e.get("primitive")
    if isinstance(prim, dict):
        ptype = prim.get("__type") or prim.get("__class") or ""
        m = prim.get("mMesh")
        if isinstance(m, dict):
            mesh = m.get("mSimpleMeshName") or m.get("mMeshName") or ""
        elif isinstance(m, str):
            mesh = m

    def read_float(val, default=0.0):
        if isinstance(val, (int, float)):
            return float(val)
        if isinstance(val, dict):
            cv = val.get("constantValue")
            if isinstance(cv, (int, float)):
                return float(cv)
            dyn = val.get("dynamics")
            if isinstance(dyn, dict):
                vals = dyn.get("values")
                if isinstance(vals, (list, tuple)) and vals and isinstance(vals[0], (int, float)):
                    return float(vals[0])
        return default

    def read_vec3(val, default=(1.0, 1.0, 1.0)):
        if isinstance(val, (list, tuple)) and len(val) >= 3:
            return (float(val[0]), float(val[1]), float(val[2]))
        if isinstance(val, dict):
            cv = val.get("constantValue")
            if isinstance(cv, (list, tuple)) and len(cv) >= 3:
                return (float(cv[0]), float(cv[1]), float(cv[2]))
        return default

    def read_color_keys(val):
        keys = []
        if isinstance(val, dict):
            dyn = val.get("dynamics")
            if isinstance(dyn, dict):
                times = dyn.get("times") or []
                values = dyn.get("values") or []
                for t, c in zip(times, values):
                    if isinstance(c, (list, tuple)) and len(c) >= 4:
                        keys.append({
                            "t": round(float(t), 3),
                            "r": round(max(0.0, min(1.0, float(c[0]))), 3),
                            "g": round(max(0.0, min(1.0, float(c[1]))), 3),
                            "b": round(max(0.0, min(1.0, float(c[2]))), 3),
                            "a": round(max(0.0, min(1.0, float(c[3]))), 3),
                        })
            if not keys:
                cv = val.get("constantValue")
                if isinstance(cv, (list, tuple)) and len(cv) >= 4:
                    keys.append({
                        "t": 0.0,
                        "r": round(max(0.0, min(1.0, float(cv[0]))), 3),
                        "g": round(max(0.0, min(1.0, float(cv[1]))), 3),
                        "b": round(max(0.0, min(1.0, float(cv[2]))), 3),
                        "a": round(max(0.0, min(1.0, float(cv[3]))), 3),
                    })
        return keys

    td = e.get("texDiv")
    cols, rows = 1, 1
    if isinstance(td, (list, tuple)) and len(td) >= 2:
        c0 = int(round(abs(float(td[0]))))
        r0 = int(round(abs(float(td[1]))))
        cols = max(1, min(8, c0 if c0 >= 1 else 1))
        rows = max(1, min(8, r0 if r0 >= 1 else 1))

    bm_raw = int(e.get("blendMode", 1) or 1)
    blend = "Additive" if bm_raw in (4, 5) else "AlphaBlend"

    return {
        "emitterName": str(e.get("emitterName") or "unnamed"),
        "texture": str(tex),
        "mesh": str(mesh),
        "ptype": str(ptype),
        "blendModeRaw": bm_raw,
        "blendMode": blend,
        "texDiv": [cols, rows],
        "lifetime": read_float(e.get("particleLifetime"), 0.5),
        "rate": read_float(e.get("rate"), 1.0),
        "scale": read_vec3(e.get("birthScale0"), (1.0, 1.0, 1.0)),
        "colorKeys": read_color_keys(e.get("color")),
    }


def find_riot_asset_maps(systems: dict[str, dict]) -> tuple[dict[str, str], dict[str, str]]:
    """Build exact lowercase basename -> full Riot WAD path lookup from parsed bin systems."""
    tex_map: dict[str, str] = {}
    mesh_map: dict[str, str] = {}
    for sysdef in systems.values():
        ems = list(sysdef.get("complexEmitterDefinitionData") or []) + list(
            sysdef.get("simpleEmitterDefinitionData") or []
        )
        for e in ems:
            if not isinstance(e, dict):
                continue
            f = extract_emitter_fields(e)
            if f["texture"]:
                tex_map[os.path.basename(f["texture"]).lower()] = f["texture"]
            if f["mesh"]:
                mesh_map[os.path.basename(f["mesh"]).lower()] = f["mesh"]
    return tex_map, mesh_map


# =============================================================================
# 2. AUTHENTIC RIOT MESH DEFINITIONS (ZERO WRONG MAPPINGS!)
# =============================================================================

# Format: mesh_id -> (wad_group, riot_mesh_basename, orient_mode)
# orient_mode:
#   "upright_y0"  : stand tall along +Y with bottom at Y=0, preserve aspect ratio (scaled by 1/100 -> meters)
#   "wall_z_face" : keep Riot upright Y=0..max, face curve along +Z, normalize width=1 (half=0.5), height=1
#   "flat_xz"     : rotate XY-plane mesh (like Zed_Shuriken.scb) flat onto XZ plane, normalize radius=1
#   "cone_z"      : rotate Y-axis cone (LeeSin_Base_Q_Mis_Cone.scb) so nose points +Z, normalize len=1
#   "centered_1"  : center around origin, normalize max radius=1
AUTHENTIC_MESHES = {
    # Yasuo
    "yasuo_tornado_outer": ("yasuo", "yasuo_base_e_big_tonado.scb", "upright_y0_unit"),
    "yasuo_tornado_shape": ("yasuo", "yasuo_base_e_big_tonado_shape.scb", "upright_y0_unit"),
    "yasuo_windwall_main": ("yasuo", "yasuo_w_windwall_mesh.scb", "wall_z_face"),
    "yasuo_windwall_side": ("yasuo", "yasuo_w_windwall_side_mesh.scb", "wall_z_face"),
    "yasuo_eq_blade_trail": ("yasuo", "yasuo_base_e_q_blade_trail.scb", "centered_1"),
    "yasuo_eq_slash_black": ("yasuo", "yasuo_base_e_q_slash_black.scb", "centered_1"),
    "yasuo_eq_inner_circle": ("yasuo", "yasuo_e_slash_inner_circle.scb", "centered_1"),
    "yasuo_r_ground_blast": ("yasuo", "yasuo_base_r_ground_blast.scb", "upright_y0_unit"),
    "yasuo_q2_swirl": ("yasuo", "yasuo_base_q_second_swirl.scb", "along_z_unit"),
    # Lee Sin (ASU)
    "leesin_q_cone": ("leesin", "leesin_base_q_mis_cone.scb", "cone_z"),
    "leesin_q_shockwave": ("leesin", "leesin_base_q_shockwave_low1.scb", "cone_z"),
    "leesin_q2_energyflame": ("leesin", "leesin_base_q_mis_01_energyflame.scb", "cone_z"),
    "leesin_p_flurry_mesh": ("leesin", "leesin_base_p_flurry_mesh.scb", "centered_1"),
    "leesin_e1_swirls": ("leesin", "leesin_base_e_tar_tornado_swirls_v03.scb", "upright_y0_unit"),
    "leesin_w_sphere": ("leesin", "leesin_base_w_sphere_01.scb", "centered_1"),
    "leesin_w_cylinder": ("leesin", "leesin_base_w_cylinder.scb", "centered_1"),
    "leesin_r_swoop": ("leesin", "leesin_base_r_swoop.scb", "centered_1"),
    # Zed (ZERO Xerath mesh!)
    "zed_shuriken": ("zed", "zed_shuriken.scb", "flat_xz"),
    "zed_e_gravitywell": ("zed", "darksov_gravitywell.scb", "upright_y0_unit"),
}


def normalize_authentic_mesh(verts: np.ndarray, orient_mode: str) -> tuple[np.ndarray, list[float]]:
    """Normalize Riot mesh coordinates cleanly into Unity left-handed meters (+Y up)."""
    v = verts.copy()
    raw_ext = (v.max(axis=0) - v.min(axis=0)) / 100.0
    raw_meters = [round(float(raw_ext[0]), 3), round(float(raw_ext[1]), 3), round(float(raw_ext[2]), 3)]

    if orient_mode == "upright_y0_unit":
        v[:, 0] -= 0.5 * (v[:, 0].min() + v[:, 0].max())
        v[:, 2] -= 0.5 * (v[:, 2].min() + v[:, 2].max())
        v[:, 1] -= v[:, 1].min()
        h = max(1e-4, float(v[:, 1].max()))
        xz = max(1e-4, float(np.max(np.sqrt(v[:, 0] ** 2 + v[:, 2] ** 2))))
        v[:, 0] /= xz
        v[:, 2] /= xz
        v[:, 1] /= h
    elif orient_mode == "along_z_unit":
        # yasuo_base_q_second_swirl.scb is authored along Z (ext ~ 5.3 x 4.5 x 32.9 m).
        # Normalize Z span to [-0.5, +0.5] (length=1.0) and XY radius to 1.0 so scale=(w, h, len) works cleanly.
        cx = 0.5 * (v[:, 0].min() + v[:, 0].max())
        cy = 0.5 * (v[:, 1].min() + v[:, 1].max())
        cz = 0.5 * (v[:, 2].min() + v[:, 2].max())
        span_z = max(1e-4, float(v[:, 2].max() - v[:, 2].min()))
        xy_rad = max(1e-4, float(np.max(np.sqrt((v[:, 0] - cx) ** 2 + (v[:, 1] - cy) ** 2))))
        v[:, 0] = (v[:, 0] - cx) / xy_rad
        v[:, 1] = (v[:, 1] - cy) / xy_rad
        v[:, 2] = (v[:, 2] - cz) / span_z
    elif orient_mode == "wall_z_face":
        # yasuo_w_windwall_mesh.scb: rawExt=(76.1, 132.9, 46.9), yRange=(0..132.9) -> ALREADY upright +Y!
        # Normalize X to [-0.5, 0.5] (span=1.0), Y to [0.0, 1.0] (height=1.0), Z centered & scaled proportionally to X
        cx = 0.5 * (v[:, 0].min() + v[:, 0].max())
        cz = 0.5 * (v[:, 2].min() + v[:, 2].max())
        span_x = max(1e-4, float(v[:, 0].max() - v[:, 0].min()))
        span_y = max(1e-4, float(v[:, 1].max() - v[:, 1].min()))
        v[:, 0] = (v[:, 0] - cx) / span_x
        v[:, 1] = (v[:, 1] - v[:, 1].min()) / span_y
        v[:, 2] = (v[:, 2] - cz) / span_x
    elif orient_mode == "flat_xz":
        # Zed_Shuriken.scb is authored in XY plane (13.5 x 13.9 x 1.6) -> rotate 90 deg around X so it spins flat in XZ
        v -= 0.5 * (v.min(axis=0) + v.max(axis=0))
        v = np.stack([v[:, 0], v[:, 2], -v[:, 1]], axis=1)
        rad = max(1e-4, float(np.max(np.linalg.norm(v, axis=1))))
        v /= rad
    elif orient_mode == "cone_z":
        # LeeSin_Base_Q_Mis_Cone.scb & shockwave are authored along Y -> rotate +90 deg around X so cone points +Z
        v -= 0.5 * (v.min(axis=0) + v.max(axis=0))
        v = np.stack([v[:, 0], -v[:, 2], v[:, 1]], axis=1)
        rad = max(1e-4, float(np.max(np.linalg.norm(v, axis=1))))
        v /= rad
    else:
        # centered_1
        v -= 0.5 * (v.min(axis=0) + v.max(axis=0))
        rad = max(1e-4, float(np.max(np.linalg.norm(v, axis=1))))
        v /= rad

    return v.astype(np.float32), raw_meters


# =============================================================================
# 3. AUTHENTIC RIOT TEXTURE CATALOG (ALL EMITTER TEXTURES + SHARED/SUMMONERS)
# =============================================================================

# Format: slot_id -> (wad_group, riot_tex_basename_or_path, texDiv [cols, rows], blendMode ["AlphaBlend"|"Additive"], preserveDarkAlpha)
# preserveDarkAlpha=True for black shadow smoke/slashes so we NEVER kill dark pixels into transparency!
AUTHENTIC_TEXTURES = {
    # --- YASUO ---
    "yasuo_q3_tornado_body": ("yasuo", "Yasuo_base_Q_tonado_wind_cas.tex", [1, 1], "Additive", False),
    "yasuo_q3_tornado_shape": ("yasuo", "Yasuo_base_E_tonado.tex", [1, 1], "Additive", False),
    "yasuo_q3_ground_ring": ("yasuo", "Yasuo_base_Z_wind_blow_mis_01.tex", [1, 1], "AlphaBlend", False),
    "yasuo_q3_ground_shape": ("yasuo", "Yasuo_Q_tornado_ground_shape_cas.tex", [1, 1], "AlphaBlend", True),
    "yasuo_q3_smoke": ("yasuo", "Yasuo_Q_smoke.tex", [2, 2], "AlphaBlend", False),
    "yasuo_q3_ground_dirt": ("yasuo", "Yasuo_Base_Q_ground_dirt_mis.tex", [2, 2], "AlphaBlend", True),
    "yasuo_q3_blast": ("yasuo", "Yasuo_Q_tornado_blast.tex", [1, 1], "Additive", False),
    "yasuo_q3_indicator_ring": ("yasuo", "Yasuo_Base_Q3_indicator_ring.tex", [1, 1], "Additive", False),
    "yasuo_w_wall_main": ("yasuo", "Yasuo_W_windwall_main.tex", [1, 1], "Additive", False),
    "yasuo_w_wall_main2": ("yasuo", "Yasuo_W_windwall_main_02.tex", [1, 1], "Additive", False),
    "yasuo_w_wind_blow": ("yasuo", "Yasuo_wind_blow_01_redraw.tex", [1, 1], "Additive", False),
    "yasuo_w_wispy": ("yasuo", "Yasuo_W_wind_wispy.tex", [4, 4], "AlphaBlend", False),
    "yasuo_w_indicator": ("yasuo", "Yasuo_base_W_windwall_indicator.tex", [1, 1], "Additive", False),
    "yasuo_w_ground_crack": ("yasuo", "Yasuo_Base_W_windwall_groud_crack.tex", [1, 1], "AlphaBlend", True),
    "yasuo_w_dash_smoke": ("yasuo", "Yasuo_E_dash_smoke.tex", [2, 2], "AlphaBlend", False),
    "yasuo_w_distort": ("yasuo", "Yasuo_w_windwall_distort_text.tex", [1, 1], "AlphaBlend", False),
    "yasuo_w_crack_spark": ("yasuo", "Yasuo_base_W_crack_spark.tex", [2, 2], "Additive", False),
    "yasuo_eq_fill": ("yasuo", "Yasuo_base_EQ_fill_circle_cas.tex", [1, 1], "AlphaBlend", True),
    "yasuo_eq_black": ("yasuo", "Yasuo_base_E_dash_black.tex", [1, 1], "AlphaBlend", True),
    "yasuo_eq_white": ("yasuo", "Yasuo_base_E_dash_white.tex", [1, 1], "Additive", False),
    "yasuo_eq_inner_wind": ("yasuo", "Yasuo_wind_blow_01.tex", [1, 1], "Additive", False),
    "yasuo_eq_blade_hit": ("yasuo", "Yasuo_Base_Q_wind_hit_tar.tex", [1, 1], "Additive", False),
    "yasuo_q1_sword": ("yasuo", "Yasuo_Q_sword.tex", [1, 1], "Additive", False),
    "yasuo_q1_thrust": ("yasuo", "Yasuo_base_Q_tornado_blade.tex", [1, 1], "Additive", False),
    "yasuo_e_timer_ring": ("yasuo", "Yasuo_base_E_timer_ring.tex", [1, 1], "Additive", False),
    "yasuo_e_dash_flash": ("yasuo", "Yasuo_E_dash_flash.tex", [1, 1], "Additive", False),
    "yasuo_e_dash_sub": ("yasuo", "Yasuo_base_e_dash_sub.tex", [1, 1], "AlphaBlend", False),
    "yasuo_r_ground_crack": ("yasuo", "Yasuo_Base_R_Ground_crack.tex", [1, 1], "AlphaBlend", True),
    "yasuo_r_wind_blast": ("yasuo", "Yasuo_base_r_wind_blast.tex", [1, 1], "Additive", False),
    "yasuo_r_exp_ring": ("yasuo", "Yasuo_Base_R_land_exp_ring.tex", [1, 1], "AlphaBlend", False),
    "yasuo_aa_slash_1": ("yasuo", "Yasuo_Basic_attack_trail.tex", [1, 1], "Additive", False),
    "yasuo_aa_slash_2": ("yasuo", "Yasuo_basic_attack_impact_slash.tex", [1, 1], "AlphaBlend", False),
    "yasuo_crit_flare": ("yasuo", "Yasuo_base_BA_Crit_flare.tex", [1, 1], "Additive", False),
    "yasuo_hit_spark": ("yasuo", "Yasuo_base_Q_hit_spark_tar.tex", [2, 2], "AlphaBlend", False),

    # --- LEE SIN (ASU) ---
    "leesin_q1_orb": ("leesin", "Base_Leesin_Q_Mis_Orb_02.tex", [1, 1], "AlphaBlend", False),
    "leesin_q1_front": ("leesin", "Base_Leesin_Q_Mis_Front_02.tex", [1, 1], "Additive", False),
    "leesin_q1_noise": ("leesin", "Base_Leesin_Noise_01.tex", [1, 1], "Additive", False),
    "leesin_q1_rays": ("leesin", "Base_Leesin_Rays.tex", [1, 1], "Additive", False),
    "leesin_q1_trail_soft": ("leesin", "Leesin_Base_Z_Trail_Soft.tex", [1, 1], "AlphaBlend", False),
    "leesin_q1_smoke_trail": ("leesin", "LeeSin_Base_Q_smokeTrail_02.tex", [1, 1], "AlphaBlend", False),
    "leesin_q1_trail_helix": ("leesin", "Base_Leesin_Q_Mis_Trail.tex", [1, 1], "Additive", False),
    "leesin_q1_mark": ("leesin", "Base_Leesin_Q_Mark_01.tex", [1, 1], "AlphaBlend", False),
    "leesin_q1_mark_outline": ("leesin", "Base_Leesin_Q_Mark_outline_01.tex", [1, 1], "Additive", False),
    "leesin_q1_floor": ("leesin", "Base_Leesin_Q_Mark_Floor_01.tex", [1, 1], "AlphaBlend", False),
    "leesin_q1_floor_hi": ("leesin", "Base_Leesin_Q_Mark_FloorHighlight_01.tex", [1, 1], "Additive", False),
    "leesin_q1_ring": ("leesin", "LeeSin_Base_Q_Ring_02.tex", [1, 1], "Additive", False),
    "leesin_q1_simple_glow": ("leesin", "Base_Leesin_SimpleGlow_01.tex", [1, 1], "Additive", False),
    "leesin_q1_flecks": ("leesin", "Leesin_Base_Z_Flecks.tex", [2, 2], "Additive", False),
    "leesin_w1_shield_magic": ("leesin", "Base_Leesin_W_Shield_Magic.tex", [1, 1], "AlphaBlend", False),
    "leesin_w1_shield_rim": ("leesin", "LeeSin_Base_W_Shield_1.tex", [1, 1], "Additive", False),
    "leesin_w1_cyl_marks": ("leesin", "Base_Leesin_W_Shield_Cylinder_Marks.tex", [1, 1], "Additive", False),
    "leesin_w2_ring": ("leesin", "LeeSin_Base_W_BigRing_02.tex", [1, 1], "Additive", False),
    "leesin_e1_dragon_base": ("leesin", "Base_Leesin_E_MagicDragon.tex", [1, 1], "AlphaBlend", True),
    "leesin_e1_dragon_hi": ("leesin", "Base_Leesin_E_MagicDragon_Highlights.tex", [1, 1], "Additive", False),
    "leesin_e1_cracks": ("leesin", "Base_Leesin_E_Cas_01.tex", [1, 1], "AlphaBlend", True),
    "leesin_e1_rocks": ("leesin", "LeeSin_Base_E_Rocks_2x2.tex", [2, 2], "AlphaBlend", True),
    "leesin_e1_dust": ("leesin", "Sion_Skin05_Sl_Dust_01.tex", [2, 2], "AlphaBlend", True),
    "leesin_e1_flash_ring": ("leesin", "LeeSin_Base_E_Flash_Ring.tex", [1, 1], "Additive", False),
    "leesin_e1_sparks": ("leesin", "LeeSin_Base_E_Sparks.tex", [1, 1], "Additive", False),
    "leesin_e2_cripple": ("leesin", "LeeSin_Base_E_Symbol_01.tex", [1, 1], "Additive", False),
    "leesin_r_kick_trail": ("leesin", "Leesin_Base_R_Kick_Trail.tex", [1, 1], "Additive", False),
    "leesin_r_shockwave": ("leesin", "LeeSin_Base_Q_mis_shockwave_low.tex", [1, 1], "Additive", False),
    "leesin_r_hit_bolts": ("leesin", "Leesin_Base_R_Hit_Bolts.tex", [4, 1], "Additive", False),
    "leesin_r_phys_bolts": ("leesin", "bolts_HitEffect_Physical_S_01.tex", [4, 1], "Additive", False),
    "leesin_r_blast_shapes": ("leesin", "LeeSin_Base_BlastShapes.tex", [2, 2], "Additive", False),
    "leesin_r_impact_flash": ("leesin", "LeeSin_Base_E_Impact_Flash.tex", [1, 1], "Additive", False),
    "leesin_r_flare": ("leesin", "LeeSin_Base_Flare_Building.tex", [1, 1], "Additive", False),

    # --- ZED (AUTHENTIC DARK INK & DEEP CRIMSON — ZERO PINK!) ---
    "zed_q_shuriken": ("zed", "zed_shuriken_tx.tex", [1, 1], "AlphaBlend", True),
    "zed_q_trail": ("zed", "darksov_forcetrail.tex", [1, 1], "AlphaBlend", True),
    "zed_shadow_wisps": ("zed", "zed_shadowwisps.tex", [4, 4], "AlphaBlend", True),
    "zed_w_groundshadow": ("zed", "zed_w_groundshadow.tex", [1, 2], "AlphaBlend", True),
    "zed_w_groundproj": ("zed", "zed_w_groundshadow_proj.tex", [1, 1], "AlphaBlend", True),
    "zed_e_slash": ("zed", "zed_e_slash.tex", [1, 1], "AlphaBlend", True),
    "zed_e_wisps": ("zed", "zed_e_wisps.tex", [1, 1], "AlphaBlend", True),
    "zed_e_hitslash": ("zed", "zed_e_hitslash.tex", [1, 1], "AlphaBlend", True),
    "zed_darkwave_ball": ("zed", "ASSETS/Particles/ball32_01.tex", [1, 1], "AlphaBlend", True),
    "zed_r_mark_alpha": ("zed", "Zed_Base_R_PreImpactMarker.tex", [1, 1], "AlphaBlend", True),
    "zed_r_mark_slice": ("zed", "Zed_Base_R_PreImpactMarker_slice.tex", [1, 1], "Additive", False),
    "zed_r_shuriken_head": ("zed", "Zed_R_Marker.tex", [1, 1], "AlphaBlend", True),
    "zed_r_forcebubble": ("zed", "darksov_forcebubble.tex", [1, 1], "AlphaBlend", True),
    "zed_r_blood_drops": ("zed", "BlurDrops_deep_red.tex", [4, 4], "AlphaBlend", True),
    "zed_r_blast_nova": ("zed", "blast_nova_10.tex", [1, 1], "Additive", False),
    "zed_aa_slash": ("zed", "zed_basicatk_slash.tex", [1, 1], "AlphaBlend", True),
    "zed_sparks": ("zed", "Sparks_BW.tex", [2, 2], "Additive", False),

    # --- SHARED / SUMMONERS / TURRET / MINIONS / MAP11 BRAZIERS [STEP-06D] ---
    "shared_firealpha": ("shared", "ASSETS/Shared/Particles/Library/HitEffect/Firealpha.tex", [4, 4], "Additive", False),
    "shared_hit_spark_blue": ("shared", "ASSETS/Shared/Particles/Library/HitEffect/Hit_Spark_blue.tex", [1, 1], "Additive", False),
    "shared_flare_sun": ("shared", "ASSETS/Shared/Particles/Flare-Sun_30.tex", [1, 1], "Additive", False),
    "shared_smoke": ("yasuo", "Yasuo_passive_smoke.tex", [4, 4], "AlphaBlend", False),
    "shared_glow": ("yasuo", "Yasuo_Base_I_sheath_spark_glow.tex", [1, 1], "Additive", False),
    "summoner_flash": ("yasuo", "Yasuo_base_Q_wind_hit_flash.tex", [1, 1], "Additive", False),

    # Map11 Braziers (Sru_braziers_fire_temp)
    "sru_brazier_flame": ("shared", "ASSETS/Shared/Particles/SRU_Brazier_Flame_Temp_01.tex", [4, 2], "Additive", False),
    "sru_brazier_baseglow": ("shared", "ASSETS/Shared/Particles/SRU_brazierFire_glow.tex", [1, 1], "AlphaBlend", False),
    "sru_brazier_ash": ("shared", "ASSETS/Items/3050/Particles/Env_MB_brazierFire_Ash_01.tex", [2, 2], "Additive", False),
    "sru_brazier_dust": ("shared", "ASSETS/Shared/Particles/Env_MB_brazier_dust.tex", [1, 1], "AlphaBlend", False),
    "sru_brazier_glow": ("shared", "ASSETS/Shared/Particles/SRU_Brazier_Glow_01.tex", [1, 1], "Additive", False),

    # Map11 Minion Ranged & Siege Missiles
    "minion_order_mis": ("shared", "ASSETS/Characters/SRU_OrderMinionRanged/Skins/Base/Particles/SRU_Order_CM_BA_mis_tex_blue.tex", [1, 1], "Additive", False),
    "minion_chaos_mis": ("shared", "ASSETS/Characters/SRU_ChaosMinionRanged/Skins/Base/Particles/SRU_Chaos_CM_BA_mis_tex.tex", [1, 1], "Additive", False),
    "minion_order_siege_glow": ("shared", "ASSETS/Characters/SRU_OrderMinionSiege/Skins/Base/Particles/SRU_BlueBuff_CenterGlow.tex", [1, 1], "Additive", False),
    "minion_chaos_siege_glow": ("shared", "ASSETS/Characters/SRU_ChaosMinionSiege/Skins/Base/Particles/SRU_RedBuff_CenterGlow.tex", [1, 1], "Additive", False),
    "minion_order_siege_trail": ("shared", "ASSETS/Characters/SRU_OrderMinionSiege/Skins/Base/Particles/SRU_BlueBuff_Buf_Trail.tex", [1, 1], "AlphaBlend", False),
    "minion_chaos_siege_trail": ("shared", "ASSETS/Characters/SRU_ChaosMinionSiege/Skins/Base/Particles/SRU_RedBuff_redTrailA.tex", [1, 1], "AlphaBlend", False),

    # Yasuo Q1 Steel Tempest Thrust
    "yasuo_q1_sword_sub": ("yasuo", "Yasuo_Q_sword_sub.tex", [1, 1], "AlphaBlend", False),
    "yasuo_q1_sword_shadow": ("yasuo", "Yasuo_Q_sword_shadow.tex", [1, 1], "AlphaBlend", True),
    "yasuo_q1_smoke": ("yasuo", "Yasuo_Q_smoke.tex", [2, 2], "Additive", False),
    "yasuo_q1_indicator": ("yasuo", "Yasuo_Q_indicator.tex", [1, 1], "Additive", False),
    "yasuo_q2_swirl_tex": ("yasuo", "Yasuo_base_Q_second_swirl.tex", [1, 1], "Additive", False),

    # Lee Sin ASU W2 Iron Will + Passive Flurry + E1 Peak Rings/Spikes + STEP-06D.2 authentic textures
    "leesin_w2_waves": ("leesin", "LeeSin_Base_Q_Waves.tex", [1, 1], "Additive", False),
    "leesin_w2_trail": ("leesin", "LeeSin_Base_W_trail.tex", [1, 1], "Additive", False),
    "leesin_p_hands": ("leesin", "Leesin_Base_VFX_Passive_Hands.tex", [1, 1], "Additive", False),
    "leesin_p_glow": ("leesin", "LeeSin_Base_R_Glow_01.tex", [1, 1], "Additive", False),
    "leesin_e1_shockring": ("leesin", "Leesin_Base_E_ShockRing.tex", [1, 1], "Additive", False),
    "leesin_e1_spikeray": ("leesin", "LeeSin_Base_E_SpikeRay.tex", [1, 1], "Additive", False),
    "leesin_e1_flash_ring_big": ("leesin", "LeeSin_Base_E_Flash_Ring_Big.tex", [1, 1], "Additive", False),
    "leesin_q2_mask": ("leesin", "LeeSin_Base_Q_Mask_01.tex", [1, 1], "Additive", False),
    "leesin_e1_burstwind": ("leesin", "LeeSin_Base_E_Tar_Tornado_BurstWind_V04.tex", [1, 1], "AlphaBlend", False),
}


def clean_alpha_smart(im: Image.Image, blend_mode: str, preserve_dark_alpha: bool) -> tuple[Image.Image, bool]:
    """
    Clean Riot texture alpha cleanly to eliminate black-box borders:
      - If preserve_dark_alpha is True AND image has real varying alpha -> keep native alpha intact (critical for Zed ink-black smoke!).
      - Otherwise if corners are solid opaque black (alpha >= 180 and rgb <= 18) -> synthesize soft luminance alpha with <= 10/255 cutoff.
    """
    rgba = im.convert("RGBA")
    arr = np.array(rgba, dtype=np.uint8)
    h, w, _ = arr.shape
    a = arr[:, :, 3]
    min_a, max_a = int(a.min()), int(a.max())

    # Sample 4 corners
    corners = np.array([
        arr[0, 0], arr[0, w - 1], arr[h - 1, 0], arr[h - 1, w - 1],
        arr[min(2, h - 1), min(2, w - 1)],
        arr[min(2, h - 1), max(0, w - 3)],
        arr[max(0, h - 3), min(2, w - 1)],
        arr[max(0, h - 3), max(0, w - 3)],
    ], dtype=np.float32)
    corners_opaque = float(corners[:, 3].mean()) >= 180.0
    corners_black = float(corners[:, :3].max()) <= 20.0

    needs_synth = False
    if min_a >= 245 and max_a >= 250:
        needs_synth = True
    elif corners_opaque and corners_black and not preserve_dark_alpha:
        needs_synth = True
    elif blend_mode == "Additive" and corners_opaque and corners_black:
        needs_synth = True

    if needs_synth:
        rgb_f = arr[:, :, :3].astype(np.float32)
        luma = 0.299 * rgb_f[:, :, 0] + 0.587 * rgb_f[:, :, 1] + 0.114 * rgb_f[:, :, 2]
        peak = np.maximum(np.maximum(rgb_f[:, :, 0], rgb_f[:, :, 1]), rgb_f[:, :, 2])
        mask = np.maximum(luma, peak * 0.85)
        # Hard cutoff <= 10/255 -> 0 so additive edges never leave a square tint box
        new_a = np.where(mask <= 10.0, 0.0, np.clip((mask - 10.0) / 225.0 * 255.0, 0.0, 255.0))
        arr[:, :, 3] = new_a.astype(np.uint8)
        return Image.fromarray(arr, "RGBA"), True

    # For native-alpha textures, zero out near-zero alpha noise (<= 6) to avoid bilinear haze
    if blend_mode == "Additive":
        rgb_max = arr[:, :, :3].max(axis=2)
        arr[:, :, 3] = np.where((arr[:, :, 3] <= 6) | ((rgb_max <= 8) & (arr[:, :, 3] < 40)), 0, arr[:, :, 3])
    return Image.fromarray(arr, "RGBA"), False


def fetch_texture_image(slot_id: str, wad_group: str, name_or_path: str, tex_map: dict[str, str]) -> tuple[Image.Image | None, str]:
    """Fetch authentic Riot texture from local cache -> local WADs -> CommunityDragon PNG."""
    candidates = []
    if "/" in name_or_path:
        candidates.append(name_or_path)
    bname = os.path.basename(name_or_path).lower()
    if bname in tex_map:
        candidates.insert(0, tex_map[bname])
    if wad_group == "yasuo":
        candidates.append(f"ASSETS/Characters/Yasuo/Skins/Base/Particles/{os.path.basename(name_or_path)}")
    elif wad_group == "leesin":
        candidates.append(f"ASSETS/Characters/LeeSin/Skins/Base/Particles/{os.path.basename(name_or_path)}")
    elif wad_group == "zed":
        candidates.append(f"ASSETS/Characters/Zed/Skins/Base/Particles/{os.path.basename(name_or_path)}")
        candidates.append(f"ASSETS/Particles/{os.path.basename(name_or_path)}")
    candidates.append(f"ASSETS/Shared/Particles/{os.path.basename(name_or_path)}")
    candidates.append(f"ASSETS/Shared/Particles/Library/HitEffect/{os.path.basename(name_or_path)}")

    # Deduplicate preserving order
    seen = set()
    uniq = []
    for c in candidates:
        low = c.replace("\\", "/").lstrip("/").lower()
        if low not in seen:
            seen.add(low)
            uniq.append(c)

    # 1. Local .cache PNG (already fetched from CDragon)
    for path in uniq:
        base_no_ext = os.path.splitext(path.replace("\\", "/").lstrip("/").lower())[0]
        cache_name = "tex__" + base_no_ext.replace("/", "_") + ".png"
        cpath = fra.CACHE_DIR / cache_name
        if cpath.exists() and cpath.stat().st_size > 100:
            try:
                return Image.open(cpath).convert("RGBA"), path
            except Exception:
                pass

    # 2. Local WADs (also try .2x.tex / .4x.tex mip-split files in Patch 16.x)
    wads = WAD_GROUPS[wad_group]
    for path in uniq:
        base_no_ext = os.path.splitext(path)[0]
        for variant in (path, base_no_ext + ".2x.tex", base_no_ext + ".4x.tex"):
            raw = fra.read_from_local_wads(variant, wads)
            if raw:
                im = fra.decode_riot_tex_bytes(raw)
                if im is not None:
                    return im, path

    # 3. CommunityDragon PNG fallback (cached to tools/.cache)
    for path in uniq:
        base_no_ext = os.path.splitext(path.replace("\\", "/").lstrip("/").lower())[0]
        url = fra.CDRAGON_BASE + base_no_ext + ".png"
        try:
            resp = fra.SESSION.get(url, timeout=12)
            if resp.status_code == 200 and len(resp.content) > 100:
                im = Image.open(io.BytesIO(resp.content)).convert("RGBA")
                cache_name = "tex__" + base_no_ext.replace("/", "_") + ".png"
                (fra.CACHE_DIR / cache_name).write_bytes(resp.content)
                return im, path
        except Exception:
            pass

    cached = RAW_VFX_DIR / "textures" / f"{slot_id}.png"
    if cached.exists():
        return Image.open(cached).convert("RGBA"), f"cache/{slot_id}.png"
    return None, ""


# =============================================================================
# 4. COMPILE MULTI-EMITTER SYSTEMS GROUNDED IN REAL skin0.bin.json DATA
# =============================================================================

def mk_key(t, r, g, b, a):
    return {"t": round(t, 3), "r": round(r, 3), "g": round(g, 3), "b": round(b, 3), "a": round(a, 3)}


def mk_skey(t, x, y, z):
    return {"t": round(t, 3), "x": round(x, 3), "y": round(y, 3), "z": round(z, 3)}


def build_compiled_vfx_systems(raw_systems: dict[str, dict]) -> list[dict]:
    """
    Build clean, data-driven multi-emitter VFX systems verified directly against Riot skin0.bin.json.
    Each system defines 4-8 core emitters with authentic meshes, textures, flipbook grids, blendModes,
    colorKeyframes, scaleKeyframes, velocity/acceleration, spin, and RibbonTrail configs.
    """
    def verify_riot_source(riot_name: str, emitter_names: list[str]) -> dict:
        sysdef = raw_systems.get(riot_name.lower())
        found_ems = []
        if sysdef:
            ems = list(sysdef.get("complexEmitterDefinitionData") or []) + list(
                sysdef.get("simpleEmitterDefinitionData") or []
            )
            found_ems = [str(e.get("emitterName", "")) for e in ems if isinstance(e, dict)]
        return {
            "riotSystem": riot_name,
            "verifiedInBin": sysdef is not None,
            "totalBinEmitters": len(found_ems),
            "mappedFromBinEmitters": emitter_names,
        }

    systems = [
        # =====================================================================
        # YASUO — 1. Q3 TORNADO PROJECTILE (Yasuo_Base_Q_wind_mis)
        # =====================================================================
        {
            "id": "yasuo_q3_tornado",
            "champion": "Yasuo",
            "skill": "Q3 Tornado",
            "looping": True,
            "duration": 1.6,
            "source": verify_riot_source("Yasuo_Base_Q_wind_mis", [
                "tornado", "tornado_shape", "ground_ring", "ground_shape", "smoke", "ground_dirt"
            ]),
            "emitters": [
                {
                    "name": "tornado_outer_funnel",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_q3_tornado_body",
                    "meshId": "yasuo_tornado_outer",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.55, -1.65],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.05, 0.0],
                    "localEuler": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 520.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.92, 3.90, 0.92), mk_skey(1.0, 1.02, 4.00, 1.02)],
                    "colorKeys": [mk_key(0.0, 0.68, 0.88, 0.94, 0.66), mk_key(1.0, 0.68, 0.88, 0.94, 0.66)],
                },
                {
                    "name": "tornado_inner_shape",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_q3_tornado_shape",
                    "meshId": "yasuo_tornado_shape",
                    "blendMode": "AlphaBlend",
                    "shaderMode": "Default",
                    "colorMode": "Tint",
                    "refractionStrength": 0.0,
                    "softParticleFade": 1.6,
                    "hdrBoost": 1.10,
                    "texDiv": [1, 1],
                    "uvScroll": [-0.85, -2.10],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.12, 0.0],
                    "localEuler": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, -760.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.72, 3.65, 0.72), mk_skey(1.0, 0.78, 3.75, 0.78)],
                    "colorKeys": [mk_key(0.0, 0.80, 0.94, 0.98, 0.34), mk_key(1.0, 0.80, 0.94, 0.98, 0.34)],
                },
                {
                    "name": "tornado_air_distortion",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_q3_tornado_shape",
                    "meshId": "yasuo_tornado_shape",
                    "blendMode": "AlphaBlend",
                    "shaderMode": "DistortionOnly",
                    "colorMode": "Tint",
                    "refractionStrength": 0.018,
                    "erosion": 0.08,
                    "erosionSoftness": 0.22,
                    "vFadeEdge": 0.15,
                    "softParticleFade": 1.6,
                    "hdrBoost": 1.0,
                    "texDiv": [1, 1],
                    "uvScroll": [0.65, -1.85],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.08, 0.0],
                    "localEuler": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 480.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.96, 3.85, 0.96), mk_skey(1.0, 1.06, 3.95, 1.06)],
                    "colorKeys": [mk_key(0.0, 1.0, 1.0, 1.0, 0.80), mk_key(1.0, 1.0, 1.0, 1.0, 0.80)],
                },
                {
                    "name": "tornado_ground_vortex",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_q3_ground_ring",
                    "meshId": "yasuo_tornado_shape",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [1.1, -0.6],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.04, 0.0],
                    "localEuler": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 440.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.38, 0.72, 1.38), mk_skey(1.0, 1.48, 0.78, 1.48)],
                    "colorKeys": [mk_key(0.0, 0.62, 0.70, 0.72, 0.56), mk_key(1.0, 0.62, 0.70, 0.72, 0.56)],
                },
                {
                    "name": "tornado_ground_shadow_disc",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "yasuo_q3_ground_shape",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, 0.0],
                    "birthRate": 10.0,
                    "burstCount": 2,
                    "lifetime": 0.55,
                    "spawnShape": "Point",
                    "spawnExtents": [0.15, 0.0, 0.15],
                    "localOffset": [0.0, 0.06, 0.0],
                    "velocity": [0.0, 0.0, 0.0],
                    "velocityRandom": [0.15, 0.0, 0.15],
                    "acceleration": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 260.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.75, 1.75, 1.75), mk_skey(1.0, 2.75, 2.75, 2.75)],
                    "colorKeys": [
                        mk_key(0.0, 0.32, 0.28, 0.22, 0.0),
                        mk_key(0.15, 0.32, 0.28, 0.22, 0.62),
                        mk_key(1.0, 0.26, 0.23, 0.18, 0.0),
                    ],
                },
                {
                    "name": "tornado_swirl_smoke_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "yasuo_q3_smoke",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "uvScroll": [0.0, 0.0],
                    "birthRate": 28.0,
                    "burstCount": 8,
                    "lifetime": 0.64,
                    "spawnShape": "Cylinder",
                    "spawnExtents": [0.78, 2.9, 0.78],
                    "localOffset": [0.0, 1.45, 0.0],
                    "velocity": [0.0, 2.6, 0.0],
                    "velocityRandom": [1.2, 0.8, 1.2],
                    "acceleration": [0.0, 0.5, 0.0],
                    "spinDeg": [0.0, 0.0, 240.0],
                    "orbitSpeedDeg": 440.0,
                    "scaleKeys": [mk_skey(0.0, 0.90, 0.90, 0.90), mk_skey(0.5, 1.65, 1.65, 1.65), mk_skey(1.0, 2.15, 2.15, 2.15)],
                    "colorKeys": [
                        mk_key(0.0, 0.76, 0.88, 0.92, 0.0),
                        mk_key(0.2, 0.82, 0.92, 0.96, 0.58),
                        mk_key(1.0, 0.68, 0.78, 0.82, 0.0),
                    ],
                },
                {
                    "name": "tornado_ground_dirt_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "yasuo_q3_ground_dirt",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "uvScroll": [0.0, 0.0],
                    "birthRate": 32.0,
                    "burstCount": 8,
                    "lifetime": 0.78,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [1.05, 0.25, 1.05],
                    "localOffset": [0.0, 0.24, 0.0],
                    "velocity": [0.0, 1.35, 0.0],
                    "velocityRandom": [1.8, 0.9, 1.8],
                    "acceleration": [0.0, -3.2, 0.0],
                    "spinDeg": [0.0, 0.0, 180.0],
                    "scaleKeys": [mk_skey(0.0, 0.78, 0.78, 0.78), mk_skey(0.4, 1.35, 1.35, 1.35), mk_skey(1.0, 1.75, 1.75, 1.75)],
                    "colorKeys": [
                        mk_key(0.0, 0.42, 0.35, 0.26, 0.0),
                        mk_key(0.15, 0.42, 0.35, 0.26, 0.76),
                        mk_key(0.75, 0.38, 0.32, 0.24, 0.52),
                        mk_key(1.0, 0.34, 0.28, 0.22, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # YASUO — 2. W WIND WALL (Yasuo_Base_W_windwall1 — REAL yasuo_w_windwall_mesh.scb!)
        # =====================================================================
        {
            "id": "yasuo_w_windwall",
            "champion": "Yasuo",
            "skill": "W Wind Wall",
            "looping": True,
            "duration": 3.75,
            "source": verify_riot_source("Yasuo_Base_W_windwall1", [
                "wind_wall", "wind_shape", "wind_shape2", "side_wind", "Team_Ind", "ground_crack", "wind_smoke", "distort", "ground_spark"
            ]),
            "emitters": [
                {
                    "name": "wind_wall_refraction_veil",
                    "binEmitter": "distort",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_w_distort",
                    "meshId": "yasuo_windwall_main",
                    "blendMode": "AlphaBlend",
                    "shaderMode": "DistortionOnly",
                    "colorMode": "Tint",
                    "refractionStrength": 0.022,
                    "erosion": 0.06,
                    "erosionSoftness": 0.24,
                    "vFadeEdge": 0.16,
                    "softParticleFade": 1.6,
                    "hdrBoost": 1.0,
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, -0.82],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.04, 0.0],
                    "localEuler": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 0.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 5.4, 3.05, 3.2), mk_skey(1.0, 5.4, 3.05, 3.2)],
                    "colorKeys": [mk_key(0.0, 1.0, 1.0, 1.0, 0.85), mk_key(1.0, 1.0, 1.0, 1.0, 0.85)],
                },
                {
                    "name": "wind_wall_curtain_main",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_w_wall_main",
                    "meshId": "yasuo_windwall_main",
                    "blendMode": "AlphaBlend",
                    "shaderMode": "Default",
                    "colorMode": "Tint",
                    "refractionStrength": 0.0,
                    "vFadeEdge": 0.14,
                    "softParticleFade": 1.6,
                    "hdrBoost": 1.05,
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, -0.78],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.04, 0.0],
                    "localEuler": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 0.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 5.4, 3.05, 3.2), mk_skey(1.0, 5.4, 3.05, 3.2)],
                    "colorKeys": [mk_key(0.0, 0.72, 0.90, 0.96, 0.28), mk_key(1.0, 0.72, 0.90, 0.96, 0.28)],
                },
                {
                    "name": "wind_wall_curtain_layer2",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_w_wall_main2",
                    "meshId": "yasuo_windwall_main",
                    "blendMode": "AlphaBlend",
                    "shaderMode": "Default",
                    "colorMode": "Tint",
                    "refractionStrength": 0.0,
                    "vFadeEdge": 0.16,
                    "softParticleFade": 1.6,
                    "hdrBoost": 1.02,
                    "texDiv": [1, 1],
                    "uvScroll": [0.18, -1.05],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.04, 0.14],
                    "localEuler": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 0.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 5.25, 2.90, 3.0), mk_skey(1.0, 5.25, 2.90, 3.0)],
                    "colorKeys": [mk_key(0.0, 0.68, 0.88, 0.94, 0.20), mk_key(1.0, 0.68, 0.88, 0.94, 0.20)],
                },
                {
                    "name": "wind_wall_blow_crest",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_w_wind_blow",
                    "meshId": "yasuo_windwall_main",
                    "blendMode": "Additive",
                    "shaderMode": "Default",
                    "colorMode": "Tint",
                    "vFadeEdge": 0.18,
                    "hdrBoost": 1.25,
                    "texDiv": [1, 1],
                    "uvScroll": [-0.24, -1.35],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.10, -0.10],
                    "localEuler": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 0.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 5.45, 3.12, 3.25), mk_skey(1.0, 5.45, 3.12, 3.25)],
                    "colorKeys": [mk_key(0.0, 0.52, 0.82, 0.92, 0.24), mk_key(1.0, 0.52, 0.82, 0.92, 0.24)],
                },
                {
                    "name": "wind_wall_base_indicator",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "yasuo_w_indicator",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, 0.0],
                    "birthRate": 2.5,
                    "burstCount": 1,
                    "lifetime": 0.75,
                    "spawnShape": "Point",
                    "spawnExtents": [0.0, 0.0, 0.0],
                    "localOffset": [0.0, 0.07, 0.0],
                    "velocity": [0.0, 0.0, 0.0],
                    "velocityRandom": [0.0, 0.0, 0.0],
                    "acceleration": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 0.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 5.6, 1.0, 1.45), mk_skey(1.0, 5.6, 1.0, 1.45)],
                    "colorKeys": [
                        mk_key(0.0, 0.45, 0.88, 0.96, 0.55),
                        mk_key(0.5, 0.58, 0.94, 1.0, 0.78),
                        mk_key(1.0, 0.45, 0.88, 0.96, 0.55),
                    ],
                },
                {
                    "name": "wind_wall_ground_crack",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "yasuo_w_ground_crack",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, 0.0],
                    "birthRate": 1.6,
                    "burstCount": 1,
                    "lifetime": 1.1,
                    "spawnShape": "Point",
                    "spawnExtents": [0.0, 0.0, 0.0],
                    "localOffset": [0.0, 0.05, 0.0],
                    "velocity": [0.0, 0.0, 0.0],
                    "velocityRandom": [0.0, 0.0, 0.0],
                    "acceleration": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 0.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 5.5, 1.0, 1.35), mk_skey(1.0, 5.5, 1.0, 1.35)],
                    "colorKeys": [
                        mk_key(0.0, 0.25, 0.24, 0.22, 0.52),
                        mk_key(0.7, 0.25, 0.24, 0.22, 0.48),
                        mk_key(1.0, 0.25, 0.24, 0.22, 0.0),
                    ],
                },
                {
                    "name": "wind_wall_wispy_4x4",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "yasuo_w_wispy",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [4, 4],
                    "uvScroll": [0.0, 0.0],
                    "birthRate": 22.0,
                    "burstCount": 10,
                    "lifetime": 0.95,
                    "spawnShape": "LineX",
                    "spawnExtents": [2.65, 0.25, 0.35],
                    "localOffset": [0.0, 0.25, 0.0],
                    "velocity": [0.0, 2.85, 0.0],
                    "velocityRandom": [0.45, 0.75, 0.35],
                    "acceleration": [0.0, 0.6, 0.0],
                    "spinDeg": [0.0, 0.0, 45.0],
                    "scaleKeys": [mk_skey(0.0, 0.85, 1.15, 0.85), mk_skey(0.55, 1.35, 1.75, 1.35), mk_skey(1.0, 1.65, 2.15, 1.65)],
                    "colorKeys": [
                        mk_key(0.0, 0.84, 0.94, 0.98, 0.0),
                        mk_key(0.22, 0.88, 0.96, 1.0, 0.46),
                        mk_key(0.78, 0.76, 0.90, 0.96, 0.28),
                        mk_key(1.0, 0.70, 0.86, 0.92, 0.0),
                    ],
                },
                {
                    "name": "wind_wall_wind_smoke",
                    "binEmitter": "wind_smoke",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "yasuo_w_dash_smoke",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "shaderMode": "Default",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "uvScroll": [0.0, 0.0],
                    "birthRate": 8.0,
                    "burstCount": 4,
                    "lifetime": 1.0,
                    "spawnShape": "LineX",
                    "spawnExtents": [2.65, 0.12, 0.35],
                    "localOffset": [0.0, 0.18, 0.0],
                    "velocity": [0.0, 0.65, 0.35],
                    "velocityRandom": [0.55, 0.35, 0.55],
                    "acceleration": [0.0, 0.1, 0.0],
                    "spinDeg": [0.0, 0.0, 60.0],
                    "scaleKeys": [mk_skey(0.0, 0.80, 0.80, 0.80), mk_skey(1.0, 1.55, 1.55, 1.55)],
                    "colorKeys": [
                        mk_key(0.0, 0.62, 0.70, 0.72, 0.0),
                        mk_key(0.25, 0.62, 0.70, 0.72, 0.38),
                        mk_key(1.0, 0.52, 0.60, 0.64, 0.0),
                    ],
                },
                {
                    "name": "wind_wall_ground_spark",
                    "binEmitter": "ground_spark",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "yasuo_w_crack_spark",
                    "meshId": "",
                    "blendMode": "Additive",
                    "shaderMode": "Default",
                    "colorMode": "FullColor",
                    "hdrBoost": 1.85,
                    "texDiv": [2, 2],
                    "uvScroll": [0.0, 0.0],
                    "birthRate": 14.0,
                    "burstCount": 6,
                    "lifetime": 0.40,
                    "spawnShape": "LineX",
                    "spawnExtents": [2.65, 0.08, 0.25],
                    "localOffset": [0.0, 0.12, 0.0],
                    "velocity": [0.0, 1.45, 0.20],
                    "velocityRandom": [0.85, 0.90, 0.65],
                    "acceleration": [0.0, -2.4, 0.0],
                    "spinDeg": [0.0, 0.0, 180.0],
                    "scaleKeys": [mk_skey(0.0, 0.38, 0.48, 0.38), mk_skey(0.5, 0.44, 0.55, 0.44), mk_skey(1.0, 0.14, 0.18, 0.14)],
                    "colorKeys": [
                        mk_key(0.0, 0.75, 0.96, 1.0, 0.96),
                        mk_key(0.6, 0.48, 0.88, 0.98, 0.72),
                        mk_key(1.0, 0.28, 0.74, 0.92, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # YASUO — 3. E-Q CIRCULAR WIND SLASH (Yasuo_Base_EQ_cas)
        # =====================================================================
        {
            "id": "yasuo_eq_slash",
            "champion": "Yasuo",
            "skill": "E-Q Sweeping Blade Tempest",
            "looping": False,
            "duration": 0.55,
            "source": verify_riot_source("Yasuo_Base_EQ_cas", [
                "stormDarkness", "blue_slash", "dark_wind", "inner_wind", "dark_wind1"
            ]),
            "emitters": [
                {
                    "name": "eq_ground_fill",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "yasuo_eq_fill",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, 0.0],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.48,
                    "localOffset": [0.0, 0.06, 0.0],
                    "spinDeg": [0.0, 180.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 3.6, 1.0, 3.6), mk_skey(0.35, 4.7, 1.0, 4.7), mk_skey(1.0, 5.0, 1.0, 5.0)],
                    "colorKeys": [
                        mk_key(0.0, 0.14, 0.24, 0.32, 0.0),
                        mk_key(0.18, 0.16, 0.28, 0.36, 0.48),
                        mk_key(1.0, 0.12, 0.20, 0.26, 0.0),
                    ],
                },
                {
                    "name": "eq_dark_wind_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_eq_black",
                    "meshId": "yasuo_eq_slash_black",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.8, 0.0],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.46,
                    "localOffset": [0.0, 0.72, 0.0],
                    "spinDeg": [0.0, -760.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.95, 1.0, 1.95), mk_skey(0.35, 2.55, 1.0, 2.55), mk_skey(1.0, 2.75, 1.0, 2.75)],
                    "colorKeys": [
                        mk_key(0.0, 0.12, 0.20, 0.28, 0.82),
                        mk_key(0.65, 0.16, 0.26, 0.34, 0.65),
                        mk_key(1.0, 0.12, 0.20, 0.28, 0.0),
                    ],
                },
                {
                    "name": "eq_white_slash_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_eq_white",
                    "meshId": "yasuo_eq_slash_black",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [1.2, 0.0],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.40,
                    "localOffset": [0.0, 0.80, 0.0],
                    "localEuler": [0.0, 45.0, 0.0],
                    "spinDeg": [0.0, -960.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.85, 1.0, 1.85), mk_skey(0.4, 2.55, 1.0, 2.55), mk_skey(1.0, 2.70, 1.0, 2.70)],
                    "colorKeys": [
                        mk_key(0.0, 0.80, 0.96, 1.0, 0.95),
                        mk_key(0.55, 0.48, 0.86, 0.98, 0.78),
                        mk_key(1.0, 0.35, 0.78, 0.94, 0.0),
                    ],
                },
                {
                    "name": "eq_blade_trail_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_eq_blade_hit",
                    "meshId": "yasuo_eq_blade_trail",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [1.5, 0.0],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.36,
                    "localOffset": [0.0, 0.85, 0.0],
                    "spinDeg": [0.0, -1120.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.75, 0.75, 1.75), mk_skey(0.45, 2.45, 0.85, 2.45), mk_skey(1.0, 2.65, 0.90, 2.65)],
                    "colorKeys": [
                        mk_key(0.0, 0.72, 0.95, 1.0, 0.92),
                        mk_key(0.6, 0.45, 0.85, 0.98, 0.62),
                        mk_key(1.0, 0.35, 0.78, 0.95, 0.0),
                    ],
                },
                {
                    "name": "eq_inner_wind_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_eq_inner_wind",
                    "meshId": "yasuo_eq_inner_circle",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [-0.9, 0.0],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.42,
                    "localOffset": [0.0, 0.55, 0.0],
                    "spinDeg": [0.0, -640.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.60, 1.0, 1.60), mk_skey(1.0, 2.35, 1.0, 2.35)],
                    "colorKeys": [
                        mk_key(0.0, 0.62, 0.88, 0.96, 0.65),
                        mk_key(1.0, 0.42, 0.78, 0.90, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # YASUO — 4. R LAST BREATH IMPACT (Yasuo_Base_R_land_tar)
        # =====================================================================
        {
            "id": "yasuo_r_impact",
            "champion": "Yasuo",
            "skill": "R Last Breath",
            "looping": False,
            "duration": 1.15,
            "source": verify_riot_source("Yasuo_Base_R_land_tar", [
                "ground_crack", "ground_blast", "exp_ring", "smoke", "dirt", "dark_wind"
            ]),
            "emitters": [
                {
                    "name": "r_ground_crack",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "yasuo_r_ground_crack",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 1.1,
                    "localOffset": [0.0, 0.06, 0.0],
                    "scaleKeys": [mk_skey(0.0, 2.4, 1.0, 2.4), mk_skey(0.15, 3.1, 1.0, 3.1), mk_skey(1.0, 3.2, 1.0, 3.2)],
                    "colorKeys": [
                        mk_key(0.0, 0.25, 0.24, 0.22, 0.88),
                        mk_key(0.65, 0.25, 0.24, 0.22, 0.72),
                        mk_key(1.0, 0.25, 0.24, 0.22, 0.0),
                    ],
                },
                {
                    "name": "r_ground_blast_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "yasuo_r_wind_blast",
                    "meshId": "yasuo_r_ground_blast",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, -1.8],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.52,
                    "localOffset": [0.0, 0.08, 0.0],
                    "spinDeg": [0.0, 480.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.4, 1.1, 1.4), mk_skey(0.45, 2.6, 1.9, 2.6), mk_skey(1.0, 3.0, 2.1, 3.0)],
                    "colorKeys": [
                        mk_key(0.0, 0.72, 0.94, 1.0, 0.92),
                        mk_key(0.6, 0.45, 0.85, 0.98, 0.55),
                        mk_key(1.0, 0.35, 0.75, 0.92, 0.0),
                    ],
                },
                {
                    "name": "r_exp_ring",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "yasuo_r_exp_ring",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.38,
                    "localOffset": [0.0, 0.09, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.2, 1.0, 1.2), mk_skey(1.0, 3.8, 1.0, 3.8)],
                    "colorKeys": [
                        mk_key(0.0, 0.82, 0.95, 1.0, 0.82),
                        mk_key(1.0, 0.55, 0.82, 0.92, 0.0),
                    ],
                },
                {
                    "name": "r_smoke_burst_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "yasuo_q3_smoke",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "birthRate": 0.0,
                    "burstCount": 10,
                    "lifetime": 0.68,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [1.1, 0.3, 1.1],
                    "localOffset": [0.0, 0.35, 0.0],
                    "velocity": [0.0, 1.4, 0.0],
                    "velocityRandom": [3.2, 1.2, 3.2],
                    "acceleration": [0.0, -1.2, 0.0],
                    "spinDeg": [0.0, 0.0, 140.0],
                    "scaleKeys": [mk_skey(0.0, 0.8, 0.8, 0.8), mk_skey(1.0, 1.85, 1.85, 1.85)],
                    "colorKeys": [
                        mk_key(0.0, 0.72, 0.84, 0.90, 0.55),
                        mk_key(1.0, 0.55, 0.65, 0.72, 0.0),
                    ],
                },
                {
                    "name": "r_dirt_chunks_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "yasuo_q3_ground_dirt",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "birthRate": 0.0,
                    "burstCount": 12,
                    "lifetime": 0.75,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [0.9, 0.2, 0.9],
                    "localOffset": [0.0, 0.2, 0.0],
                    "velocity": [0.0, 3.2, 0.0],
                    "velocityRandom": [3.6, 1.6, 3.6],
                    "acceleration": [0.0, -8.5, 0.0],
                    "spinDeg": [0.0, 0.0, 280.0],
                    "scaleKeys": [mk_skey(0.0, 0.55, 0.55, 0.55), mk_skey(1.0, 0.95, 0.95, 0.95)],
                    "colorKeys": [
                        mk_key(0.0, 0.42, 0.36, 0.28, 0.75),
                        mk_key(0.75, 0.38, 0.32, 0.25, 0.5),
                        mk_key(1.0, 0.35, 0.30, 0.22, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # YASUO — 5. E DASH & TIMER RING (Yasuo_Base_E_Dash + Yasuo_base_E_timer1)
        # =====================================================================
        {
            "id": "yasuo_e_dash",
            "champion": "Yasuo",
            "skill": "E Sweeping Blade Dash",
            "looping": True,
            "duration": 0.42,
            "source": verify_riot_source("Yasuo_Base_E_Dash", ["Flash", "sub_glow", "wisp"]),
            "emitters": [
                {
                    "name": "e_dash_ribbon",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "textureSlot": "yasuo_eq_inner_wind",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [-2.2, 0.0],
                    "lifetime": 0.32,
                    "localOffset": [0.0, 0.82, 0.0],
                    "ribbonWidth": 0.72,
                    "ribbonSegments": 12,
                    "colorKeys": [
                        mk_key(0.0, 0.85, 0.98, 1.0, 0.85),
                        mk_key(0.5, 0.42, 0.84, 0.96, 0.55),
                        mk_key(1.0, 0.28, 0.72, 0.88, 0.0),
                    ],
                },
                {
                    "name": "e_dash_smoke_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "yasuo_w_dash_smoke",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "birthRate": 20.0,
                    "burstCount": 3,
                    "lifetime": 0.42,
                    "spawnShape": "Point",
                    "spawnExtents": [0.25, 0.25, 0.25],
                    "localOffset": [0.0, 0.45, 0.0],
                    "velocity": [0.0, 0.4, 0.0],
                    "velocityRandom": [0.8, 0.4, 0.8],
                    "spinDeg": [0.0, 0.0, 120.0],
                    "scaleKeys": [mk_skey(0.0, 0.65, 0.65, 0.65), mk_skey(1.0, 1.35, 1.35, 1.35)],
                    "colorKeys": [
                        mk_key(0.0, 0.78, 0.90, 0.95, 0.45),
                        mk_key(1.0, 0.60, 0.76, 0.84, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # LEE SIN (ASU) — 6. Q1 SONIC WAVE MISSILE (LeeSin_Base_Q_mis_01 — JADE CYAN + RIBBON!)
        # =====================================================================
        {
            "id": "leesin_q1_missile",
            "champion": "LeeSin",
            "skill": "Q1 Sonic Wave Missile",
            "looping": True,
            "duration": 0.85,
            "source": verify_riot_source("LeeSin_Base_Q_mis_01", [
                "Energy_Flame_Alpha1", "Energy_Flame_Alpha2", "OrangeGlow", "Inner_Light2", "Trail_Flame5", "Dark Blue Trail Backing", "Big_Shockwaves_Out1"
            ]),
            "emitters": [
                {
                    "name": "q1_orange_core_glow",
                    "binEmitter": "OrangeGlow",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_q1_simple_glow",
                    "meshId": "",
                    "blendMode": "Additive",
                    "shaderMode": "Default",
                    "colorMode": "Tint",
                    "hdrBoost": 1.85,
                    "texDiv": [1, 1],
                    "birthRate": 22.0,
                    "burstCount": 2,
                    "lifetime": 0.14,
                    "localOffset": [0.0, 0.0, 0.08],
                    "scaleKeys": [mk_skey(0.0, 0.62, 0.62, 0.62), mk_skey(0.5, 0.54, 0.54, 0.54), mk_skey(1.0, 0.36, 0.36, 0.36)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.55, 0.15, 0.82),
                        mk_key(0.6, 1.0, 0.52, 0.14, 0.58),
                        mk_key(1.0, 0.95, 0.38, 0.08, 0.0),
                    ],
                },
                {
                    "name": "q1_energy_cone_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "leesin_q1_noise",
                    "meshId": "leesin_q_cone",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, -2.4],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.0, -0.15],
                    "spinDeg": [0.0, 0.0, 620.0],
                    "scaleKeys": [mk_skey(0.0, 0.62, 0.62, 1.15), mk_skey(1.0, 0.62, 0.62, 1.15)],
                    "colorKeys": [mk_key(0.0, 0.24, 0.92, 0.90, 0.88), mk_key(1.0, 0.24, 0.92, 0.90, 0.88)],
                },
                {
                    "name": "q1_energy_rays_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "leesin_q1_rays",
                    "meshId": "leesin_q_cone",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, -3.2],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.0, -0.05],
                    "spinDeg": [0.0, 0.0, -520.0],
                    "scaleKeys": [mk_skey(0.0, 0.50, 0.50, 0.92), mk_skey(1.0, 0.50, 0.50, 0.92)],
                    "colorKeys": [mk_key(0.0, 0.72, 1.0, 0.98, 0.92), mk_key(1.0, 0.72, 1.0, 0.98, 0.92)],
                },
                {
                    "name": "q1_jade_core_orb",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_q1_front",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 20.0,
                    "burstCount": 2,
                    "lifetime": 0.12,
                    "localOffset": [0.0, 0.0, 0.12],
                    "spinDeg": [0.0, 0.0, 320.0],
                    "scaleKeys": [mk_skey(0.0, 0.78, 0.78, 0.78), mk_skey(1.0, 0.62, 0.62, 0.62)],
                    "colorKeys": [
                        mk_key(0.0, 0.62, 0.98, 0.98, 0.95),
                        mk_key(1.0, 0.22, 0.86, 0.88, 0.0),
                    ],
                },
                {
                    "name": "q1_continuous_jade_ribbon",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "textureSlot": "leesin_q1_trail_soft",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [-2.6, 0.0],
                    "lifetime": 0.42,
                    "localOffset": [0.0, 0.0, 0.0],
                    "ribbonWidth": 0.76,
                    "ribbonSegments": 16,
                    "colorKeys": [
                        mk_key(0.0, 0.75, 1.0, 0.98, 0.94),
                        mk_key(0.35, 0.24, 0.88, 0.90, 0.76),
                        mk_key(0.75, 0.10, 0.56, 0.72, 0.36),
                        mk_key(1.0, 0.06, 0.36, 0.54, 0.0),
                    ],
                },
                {
                    "name": "q1_smoke_ribbon_backing",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "textureSlot": "leesin_q1_smoke_trail",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [-1.8, 0.0],
                    "lifetime": 0.45,
                    "localOffset": [0.0, 0.0, 0.0],
                    "ribbonWidth": 0.92,
                    "ribbonSegments": 16,
                    "colorKeys": [
                        mk_key(0.0, 0.12, 0.48, 0.58, 0.65),
                        mk_key(0.5, 0.08, 0.36, 0.48, 0.42),
                        mk_key(1.0, 0.06, 0.24, 0.36, 0.0),
                    ],
                },
                {
                    "name": "q1_spirit_flecks_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_q1_flecks",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "birthRate": 22.0,
                    "burstCount": 3,
                    "lifetime": 0.30,
                    "spawnShape": "Sphere",
                    "spawnExtents": [0.28, 0.28, 0.28],
                    "localOffset": [0.0, 0.0, 0.0],
                    "velocity": [0.0, 0.35, 0.0],
                    "velocityRandom": [0.9, 0.7, 0.9],
                    "spinDeg": [0.0, 0.0, 160.0],
                    "scaleKeys": [mk_skey(0.0, 0.28, 0.28, 0.28), mk_skey(1.0, 0.08, 0.08, 0.08)],
                    "colorKeys": [
                        mk_key(0.0, 0.72, 1.0, 0.98, 0.85),
                        mk_key(1.0, 0.20, 0.82, 0.88, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # LEE SIN (ASU) — 7. Q1 TARGET SPIRIT MARK (LeeSin_Base_Q_tar_indicator)
        # =====================================================================
        {
            "id": "leesin_q1_mark",
            "champion": "LeeSin",
            "skill": "Q1 Sonic Wave Spirit Mark",
            "looping": True,
            "duration": 3.0,
            "source": verify_riot_source("LeeSin_Base_Q_tar_indicator", [
                "Mark1", "Mark5", "Indicator_4", "Indicator_10", "sparks"
            ]),
            "emitters": [
                {
                    "name": "q1_overhead_eye_base",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_q1_mark",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 3.0,
                    "burstCount": 1,
                    "lifetime": 0.45,
                    "localOffset": [0.0, 2.15, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.62, 0.62, 0.62), mk_skey(0.5, 0.68, 0.68, 0.68), mk_skey(1.0, 0.62, 0.62, 0.62)],
                    "colorKeys": [
                        mk_key(0.0, 0.34, 0.94, 0.94, 0.92),
                        mk_key(0.5, 0.68, 1.0, 0.98, 0.98),
                        mk_key(1.0, 0.34, 0.94, 0.94, 0.92),
                    ],
                },
                {
                    "name": "q1_overhead_eye_outline",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_q1_mark_outline",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 3.0,
                    "burstCount": 1,
                    "lifetime": 0.45,
                    "localOffset": [0.0, 2.15, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.66, 0.66, 0.66), mk_skey(0.5, 0.74, 0.74, 0.74), mk_skey(1.0, 0.66, 0.66, 0.66)],
                    "colorKeys": [
                        mk_key(0.0, 0.45, 0.98, 1.0, 0.72),
                        mk_key(1.0, 0.35, 0.92, 0.96, 0.72),
                    ],
                },
                {
                    "name": "q1_floor_sigil",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "leesin_q1_floor",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 2.2,
                    "burstCount": 1,
                    "lifetime": 0.62,
                    "localOffset": [0.0, 0.06, 0.0],
                    "spinDeg": [0.0, 120.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.38, 1.0, 1.38), mk_skey(1.0, 1.44, 1.0, 1.44)],
                    "colorKeys": [
                        mk_key(0.0, 0.24, 0.88, 0.90, 0.72),
                        mk_key(1.0, 0.24, 0.88, 0.90, 0.72),
                    ],
                },
                {
                    "name": "q1_floor_highlight",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "leesin_q1_floor_hi",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 2.2,
                    "burstCount": 1,
                    "lifetime": 0.62,
                    "localOffset": [0.0, 0.08, 0.0],
                    "spinDeg": [0.0, -90.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.38, 1.0, 1.38), mk_skey(1.0, 1.44, 1.0, 1.44)],
                    "colorKeys": [
                        mk_key(0.0, 0.45, 0.96, 0.98, 0.68),
                        mk_key(1.0, 0.45, 0.96, 0.98, 0.68),
                    ],
                },
                {
                    "name": "q1_mark_flecks_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_q1_flecks",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "birthRate": 8.0,
                    "burstCount": 3,
                    "lifetime": 0.55,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [0.55, 0.25, 0.55],
                    "localOffset": [0.0, 0.65, 0.0],
                    "velocity": [0.0, 1.2, 0.0],
                    "velocityRandom": [0.3, 0.4, 0.3],
                    "scaleKeys": [mk_skey(0.0, 0.24, 0.24, 0.24), mk_skey(1.0, 0.06, 0.06, 0.06)],
                    "colorKeys": [
                        mk_key(0.0, 0.55, 1.0, 0.98, 0.85),
                        mk_key(1.0, 0.22, 0.88, 0.92, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # LEE SIN (ASU) — 8. W1 SAFEGUARD SHIELD (LeeSin_Base_W_Shield — REAL SPHERE + CYLINDER!)
        # =====================================================================
        {
            "id": "leesin_w1_shield",
            "champion": "LeeSin",
            "skill": "W1 Safeguard Shield",
            "looping": True,
            "duration": 2.0,
            "source": verify_riot_source("LeeSin_Base_W_Shield", [
                "SphereWind", "Marks", "ShieldOutline", "GeoAlpha_Center"
            ]),
            "emitters": [
                {
                    "name": "w1_glass_sphere_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "leesin_w1_shield_magic",
                    "meshId": "leesin_w_sphere",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.32, 0.14],
                    "fresnelMode": True,
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.96, 0.0],
                    "spinDeg": [0.0, 48.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.08, 1.08, 1.08), mk_skey(1.0, 1.08, 1.08, 1.08)],
                    "colorKeys": [mk_key(0.0, 0.34, 0.94, 0.92, 0.38), mk_key(1.0, 0.34, 0.94, 0.92, 0.38)],
                },
                {
                    "name": "w1_dragon_marks_cylinder",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "leesin_w1_cyl_marks",
                    "meshId": "leesin_w_cylinder",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [-0.45, 0.0],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.92, 0.0],
                    "spinDeg": [0.0, -75.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.12, 0.88, 1.12), mk_skey(1.0, 1.12, 0.88, 1.12)],
                    "colorKeys": [mk_key(0.0, 0.56, 0.98, 0.96, 0.58), mk_key(1.0, 0.56, 0.98, 0.96, 0.58)],
                },
                {
                    "name": "w1_rim_outline",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_w1_shield_rim",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 2.5,
                    "burstCount": 1,
                    "lifetime": 0.55,
                    "localOffset": [0.0, 0.96, 0.0],
                    "spinDeg": [0.0, 0.0, 28.0],
                    "scaleKeys": [mk_skey(0.0, 2.15, 2.15, 2.15), mk_skey(1.0, 2.22, 2.22, 2.22)],
                    "colorKeys": [
                        mk_key(0.0, 0.42, 0.96, 0.96, 0.55),
                        mk_key(1.0, 0.42, 0.96, 0.96, 0.55),
                    ],
                },
            ],
        },

        # =====================================================================
        # LEE SIN (ASU) — 9. E1 TEMPEST (LeeSin_Base_E_AOE_Explosion — DRAGON CRACKS + DUST, ZERO BLURRY ORANGE RING!)
        # =====================================================================
        {
            "id": "leesin_e1_tempest",
            "champion": "LeeSin",
            "skill": "E1 Tempest Ground Slam",
            "looping": False,
            "duration": 1.15,
            "source": verify_riot_source("LeeSin_Base_E_AOE_Explosion", [
                "blastholebright1", "blastholebright", "fast", "Smoke", "SolidBeams", "Sparks_Burst", "blast_ring"
            ]),
            "emitters": [
                {
                    "name": "e1_magic_dragon_cracks_base",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "leesin_e1_dragon_base",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 1.10,
                    "localOffset": [0.0, 0.055, 0.0],
                    "scaleKeys": [mk_skey(0.0, 3.8, 1.0, 3.8), mk_skey(0.10, 4.65, 1.0, 4.65), mk_skey(1.0, 4.75, 1.0, 4.75)],
                    "colorKeys": [
                        mk_key(0.0, 0.92, 0.78, 0.58, 0.94),
                        mk_key(0.68, 0.86, 0.72, 0.52, 0.82),
                        mk_key(1.0, 0.70, 0.58, 0.42, 0.0),
                    ],
                },
                {
                    "name": "e1_magic_dragon_highlights",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "leesin_e1_dragon_hi",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.88,
                    "localOffset": [0.0, 0.075, 0.0],
                    "scaleKeys": [mk_skey(0.0, 3.8, 1.0, 3.8), mk_skey(0.10, 4.65, 1.0, 4.65), mk_skey(1.0, 4.75, 1.0, 4.75)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.78, 0.36, 0.96),
                        mk_key(0.55, 0.95, 0.58, 0.18, 0.65),
                        mk_key(1.0, 0.85, 0.40, 0.10, 0.0),
                    ],
                },
                {
                    "name": "e1_crisp_flash_ring",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "leesin_e1_flash_ring",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.35,
                    "localOffset": [0.0, 0.085, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.4, 1.0, 1.4), mk_skey(0.55, 4.9, 1.0, 4.9), mk_skey(1.0, 5.6, 1.0, 5.6)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.85, 0.42, 0.96),
                        mk_key(0.55, 1.0, 0.56, 0.16, 0.62),
                        mk_key(1.0, 0.92, 0.34, 0.08, 0.0),
                    ],
                },
                {
                    "name": "e1_shock_ring_outer",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "leesin_e1_shockring",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.42,
                    "localOffset": [0.0, 0.095, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.6, 1.0, 1.6), mk_skey(0.45, 5.2, 1.0, 5.2), mk_skey(1.0, 5.9, 1.0, 5.9)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.82, 0.36, 0.98),
                        mk_key(0.60, 0.98, 0.52, 0.14, 0.65),
                        mk_key(1.0, 0.88, 0.30, 0.06, 0.0),
                    ],
                },
                {
                    "name": "e1_spike_rays_burst",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "leesin_e1_spikeray",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 2,
                    "lifetime": 0.32,
                    "localOffset": [0.0, 0.11, 0.0],
                    "spinDeg": [0.0, 45.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.4, 1.0, 1.4), mk_skey(0.45, 5.3, 1.0, 5.3), mk_skey(1.0, 5.8, 1.0, 5.8)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.88, 0.48, 0.95),
                        mk_key(0.55, 1.0, 0.60, 0.18, 0.60),
                        mk_key(1.0, 0.92, 0.34, 0.08, 0.0),
                    ],
                },
                {
                    "name": "e1_flash_ring_big",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "leesin_e1_flash_ring_big",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.30,
                    "localOffset": [0.0, 0.10, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.8, 1.0, 1.8), mk_skey(0.55, 5.4, 1.0, 5.4), mk_skey(1.0, 6.0, 1.0, 6.0)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.84, 0.40, 0.92),
                        mk_key(1.0, 0.95, 0.46, 0.12, 0.0),
                    ],
                },
                {
                    "name": "e1_sparks_radial",
                    "kind": "Particle",
                    "orientation": "DirectionAligned",
                    "textureSlot": "leesin_e1_sparks",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 14,
                    "lifetime": 0.45,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [1.2, 0.25, 1.2],
                    "localOffset": [0.0, 0.25, 0.0],
                    "velocity": [0.0, 2.5, 0.0],
                    "velocityRandom": [5.8, 2.0, 5.8],
                    "acceleration": [0.0, -4.5, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.45, 1.05, 0.45), mk_skey(1.0, 0.25, 0.65, 0.25)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.90, 0.50, 0.98),
                        mk_key(1.0, 1.0, 0.45, 0.10, 0.0),
                    ],
                },
                {
                    "name": "e1_ground_dust_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_e1_dust",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "birthRate": 0.0,
                    "burstCount": 14,
                    "lifetime": 0.72,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [1.8, 0.18, 1.8],
                    "localOffset": [0.0, 0.28, 0.0],
                    "velocity": [0.0, 1.15, 0.0],
                    "velocityRandom": [2.8, 0.9, 2.8],
                    "acceleration": [0.0, -1.4, 0.0],
                    "spinDeg": [0.0, 0.0, 110.0],
                    "scaleKeys": [mk_skey(0.0, 0.85, 0.85, 0.85), mk_skey(0.45, 1.55, 1.55, 1.55), mk_skey(1.0, 2.05, 2.05, 2.05)],
                    "colorKeys": [
                        mk_key(0.0, 0.56, 0.46, 0.34, 0.0),
                        mk_key(0.15, 0.56, 0.46, 0.34, 0.58),
                        mk_key(0.75, 0.48, 0.40, 0.30, 0.35),
                        mk_key(1.0, 0.42, 0.35, 0.26, 0.0),
                    ],
                },
                {
                    "name": "e1_flying_rocks_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_e1_rocks",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "birthRate": 0.0,
                    "burstCount": 14,
                    "lifetime": 0.65,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [1.4, 0.15, 1.4],
                    "localOffset": [0.0, 0.18, 0.0],
                    "velocity": [0.0, 4.2, 0.0],
                    "velocityRandom": [3.8, 1.8, 3.8],
                    "acceleration": [0.0, -11.5, 0.0],
                    "spinDeg": [0.0, 0.0, 340.0],
                    "scaleKeys": [mk_skey(0.0, 0.42, 0.42, 0.42), mk_skey(0.7, 0.48, 0.48, 0.48), mk_skey(1.0, 0.18, 0.18, 0.18)],
                    "colorKeys": [
                        mk_key(0.0, 0.62, 0.48, 0.28, 0.95),
                        mk_key(0.8, 0.52, 0.40, 0.24, 0.85),
                        mk_key(1.0, 0.42, 0.34, 0.20, 0.0),
                    ],
                },
                {
                    "name": "e1_tornado_swirls_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "leesin_e1_burstwind",
                    "meshId": "leesin_e1_swirls",
                    "blendMode": "AlphaBlend",
                    "shaderMode": "MaskErosion",
                    "colorMode": "Tint",
                    "erosion": 0.22,
                    "erosionSoftness": 0.24,
                    "vFadeEdge": 0.20,
                    "hdrBoost": 1.15,
                    "texDiv": [1, 1],
                    "uvScroll": [0.65, -1.8],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.44,
                    "localOffset": [0.0, 0.06, 0.0],
                    "spinDeg": [0.0, 320.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 2.0, 1.1, 2.0), mk_skey(0.55, 3.3, 1.45, 3.3), mk_skey(1.0, 3.8, 1.65, 3.8)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.80, 0.38, 0.52),
                        mk_key(0.55, 0.96, 0.58, 0.18, 0.34),
                        mk_key(1.0, 0.84, 0.36, 0.08, 0.0),
                    ],
                },
                {
                    "name": "e1_impact_bolts_4x1",
                    "kind": "Particle",
                    "orientation": "DirectionAligned",
                    "textureSlot": "leesin_r_phys_bolts",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [4, 1],
                    "birthRate": 0.0,
                    "burstCount": 10,
                    "lifetime": 0.28,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [0.8, 0.25, 0.8],
                    "localOffset": [0.0, 0.32, 0.0],
                    "velocity": [0.0, 2.2, 0.0],
                    "velocityRandom": [5.5, 1.8, 5.5],
                    "acceleration": [0.0, -2.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.45, 0.95, 0.45), mk_skey(1.0, 0.65, 1.45, 0.65)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.88, 0.52, 0.95),
                        mk_key(0.55, 1.0, 0.56, 0.18, 0.72),
                        mk_key(1.0, 0.92, 0.32, 0.08, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # LEE SIN (ASU) — 10. R DRAGON'S RAGE KICK + IMPACT (LeeSin_Base_R_kick_cas + LeeSin_Base_R_impact)
        # =====================================================================
        {
            "id": "leesin_r_kick",
            "champion": "LeeSin",
            "skill": "R Dragon's Rage",
            "looping": False,
            "duration": 0.55,
            "source": verify_riot_source("LeeSin_Base_R_impact", [
                "WeaponStreak1 (R_kick_cas)", "Big_Shockwaves_Out (R_kick_cas)", "SolidBeams", "FireWave", "Spikes", "CenterFlare", "vecalign"
            ]),
            "emitters": [
                {
                    "name": "r_kick_swoop_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "leesin_r_kick_trail",
                    "meshId": "leesin_r_swoop",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "uvScroll": [1.8, 0.0],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.34,
                    "localOffset": [0.0, 1.08, 0.45],
                    "spinDeg": [0.0, -520.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.85, 1.35, 1.85), mk_skey(0.5, 2.35, 1.55, 2.35), mk_skey(1.0, 2.55, 1.60, 2.55)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.85, 0.42, 0.98),
                        mk_key(0.6, 1.0, 0.55, 0.16, 0.75),
                        mk_key(1.0, 0.90, 0.30, 0.08, 0.0),
                    ],
                },
                {
                    "name": "r_shockwave_cone_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "leesin_r_shockwave",
                    "meshId": "leesin_q_shockwave",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, -2.2],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.40,
                    "localOffset": [0.0, 1.05, 1.35],
                    "spinDeg": [0.0, 0.0, 320.0],
                    "scaleKeys": [mk_skey(0.0, 0.85, 0.85, 1.15), mk_skey(0.45, 2.15, 2.15, 2.55), mk_skey(1.0, 2.75, 2.75, 3.15)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.88, 0.56, 0.94),
                        mk_key(0.55, 1.0, 0.56, 0.18, 0.65),
                        mk_key(1.0, 0.92, 0.34, 0.08, 0.0),
                    ],
                },
                {
                    "name": "r_hit_bolts_4x1",
                    "kind": "Particle",
                    "orientation": "DirectionAligned",
                    "textureSlot": "leesin_r_hit_bolts",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [4, 1],
                    "birthRate": 0.0,
                    "burstCount": 14,
                    "lifetime": 0.34,
                    "spawnShape": "Sphere",
                    "spawnExtents": [0.35, 0.35, 0.35],
                    "localOffset": [0.0, 1.10, 1.25],
                    "velocity": [0.0, 0.8, 6.5],
                    "velocityRandom": [4.5, 3.5, 4.5],
                    "acceleration": [0.0, -1.5, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.55, 1.25, 0.55), mk_skey(0.5, 0.85, 1.95, 0.85), mk_skey(1.0, 0.45, 1.65, 0.45)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.95, 0.72, 1.0),
                        mk_key(0.55, 1.0, 0.62, 0.22, 0.85),
                        mk_key(1.0, 0.95, 0.32, 0.08, 0.0),
                    ],
                },
                {
                    "name": "r_fire_wave_4x4",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "shared_firealpha",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [4, 4],
                    "birthRate": 0.0,
                    "burstCount": 10,
                    "lifetime": 0.38,
                    "spawnShape": "Sphere",
                    "spawnExtents": [0.45, 0.45, 0.45],
                    "localOffset": [0.0, 1.05, 1.25],
                    "velocity": [0.0, 0.9, 3.8],
                    "velocityRandom": [2.8, 1.8, 2.8],
                    "spinDeg": [0.0, 0.0, 180.0],
                    "scaleKeys": [mk_skey(0.0, 0.75, 0.75, 0.75), mk_skey(0.45, 1.45, 1.45, 1.45), mk_skey(1.0, 1.75, 1.75, 1.75)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.88, 0.42, 0.92),
                        mk_key(0.5, 1.0, 0.48, 0.12, 0.68),
                        mk_key(1.0, 0.82, 0.18, 0.04, 0.0),
                    ],
                },
                {
                    "name": "r_blast_shapes_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_r_blast_shapes",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "birthRate": 0.0,
                    "burstCount": 6,
                    "lifetime": 0.30,
                    "spawnShape": "Sphere",
                    "spawnExtents": [0.25, 0.25, 0.25],
                    "localOffset": [0.0, 1.12, 1.25],
                    "velocity": [0.0, 0.4, 2.2],
                    "velocityRandom": [1.8, 1.4, 1.8],
                    "spinDeg": [0.0, 0.0, 220.0],
                    "scaleKeys": [mk_skey(0.0, 1.15, 1.15, 1.15), mk_skey(1.0, 2.35, 2.35, 2.35)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.94, 0.68, 0.95),
                        mk_key(0.5, 1.0, 0.58, 0.18, 0.72),
                        mk_key(1.0, 0.90, 0.28, 0.06, 0.0),
                    ],
                },
                {
                    "name": "r_center_flare",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "leesin_r_flare",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 2,
                    "lifetime": 0.22,
                    "localOffset": [0.0, 1.12, 1.20],
                    "spinDeg": [0.0, 0.0, 90.0],
                    "scaleKeys": [mk_skey(0.0, 1.85, 1.85, 1.85), mk_skey(1.0, 3.10, 3.10, 3.10)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.96, 0.80, 1.0),
                        mk_key(1.0, 1.0, 0.52, 0.12, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # ZED — 11. Q RAZOR SHURIKEN (Zed_Base_Q_Mis + Zed_Base_Q_Mis_Child_Trail — CONTINUOUS CRIMSON-BLACK RIBBON!)
        # =====================================================================
        {
            "id": "zed_q_shuriken",
            "champion": "Zed",
            "skill": "Q Razor Shuriken",
            "looping": True,
            "duration": 0.85,
            "source": verify_riot_source("Zed_Base_Q_Mis", [
                "blade (Zed_Shuriken.scb)", "Trailsub (Child_Trail)", "ShadowWisps (Child_Trail)"
            ]),
            "emitters": [
                {
                    "name": "q_shuriken_mesh_3d",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "zed_q_shuriken",
                    "meshId": "zed_shuriken",
                    "blendMode": "AlphaBlend",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 1380.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.54, 0.54, 0.54), mk_skey(1.0, 0.54, 0.54, 0.54)],
                    "colorKeys": [mk_key(0.0, 1.0, 1.0, 1.0, 1.0), mk_key(1.0, 1.0, 1.0, 1.0, 1.0)],
                },
                {
                    "name": "q_continuous_ink_ribbon",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "textureSlot": "zed_q_trail",
                    "meshId": "",
                    "blendMode": "DarkInk",
                    "shaderMode": "DarkInk",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [-2.4, 0.0],
                    "lifetime": 0.42,
                    "localOffset": [0.0, -0.02, 0.0],
                    "ribbonWidth": 1.05,
                    "ribbonSegments": 16,
                    "colorKeys": [
                        mk_key(0.0, 0.0, 0.0, 0.0, 0.98),
                        mk_key(0.35, 0.0, 0.0, 0.0, 0.94),
                        mk_key(0.75, 0.0, 0.0, 0.0, 0.72),
                        mk_key(1.0, 0.0, 0.0, 0.0, 0.0),
                    ],
                },
                {
                    "name": "q_continuous_crimson_core_ribbon",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "textureSlot": "zed_q_trail",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "shaderMode": "Default",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [-3.0, 0.0],
                    "lifetime": 0.30,
                    "localOffset": [0.0, 0.02, 0.0],
                    "ribbonWidth": 0.44,
                    "ribbonSegments": 16,
                    "colorKeys": [
                        mk_key(0.0, 0.92, 0.05, 0.08, 0.98),
                        mk_key(0.5, 0.60, 0.03, 0.05, 0.80),
                        mk_key(1.0, 0.18, 0.01, 0.03, 0.0),
                    ],
                },
                {
                    "name": "q_shadow_wisps_4x4",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_shadow_wisps",
                    "meshId": "",
                    "blendMode": "DarkInk",
                    "shaderMode": "DarkInk",
                    "colorMode": "Tint",
                    "texDiv": [4, 4],
                    "birthRate": 22.0,
                    "burstCount": 3,
                    "lifetime": 0.36,
                    "spawnShape": "Point",
                    "spawnExtents": [0.16, 0.16, 0.16],
                    "localOffset": [0.0, 0.0, 0.0],
                    "velocity": [0.0, 0.45, 0.0],
                    "velocityRandom": [0.55, 0.35, 0.55],
                    "spinDeg": [0.0, 0.0, 140.0],
                    "scaleKeys": [mk_skey(0.0, 0.56, 0.56, 0.56), mk_skey(1.0, 1.05, 1.05, 1.05)],
                    "colorKeys": [
                        mk_key(0.0, 0.0, 0.0, 0.0, 0.94),
                        mk_key(0.6, 0.0, 0.0, 0.0, 0.72),
                        mk_key(1.0, 0.0, 0.0, 0.0, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # ZED — 12. W LIVING SHADOW IDLE (Zed_Base_Clone_idle — INK-BLACK SMOKE, ZERO PINK FOOT RING!)
        # =====================================================================
        {
            "id": "zed_w_shadow_idle",
            "champion": "Zed",
            "skill": "W Living Shadow Idle",
            "looping": True,
            "duration": 5.0,
            "source": verify_riot_source("Zed_Base_Clone_idle", [
                "ShadowWisps", "ShadowWisps2", "darkwave"
            ]),
            "emitters": [
                {
                    "name": "w_ground_darkwave",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "zed_w_groundshadow",
                    "meshId": "",
                    "blendMode": "DarkInk",
                    "shaderMode": "DarkInk",
                    "colorMode": "Tint",
                    "texDiv": [1, 2],
                    "birthRate": 2.2,
                    "burstCount": 1,
                    "lifetime": 0.90,
                    "localOffset": [0.0, 0.055, 0.0],
                    "spinDeg": [0.0, -70.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 2.05, 1.0, 2.05), mk_skey(1.0, 2.45, 1.0, 2.45)],
                    "colorKeys": [
                        mk_key(0.0, 0.0, 0.0, 0.0, 0.0),
                        mk_key(0.20, 0.0, 0.0, 0.0, 0.95),
                        mk_key(0.75, 0.0, 0.0, 0.0, 0.82),
                        mk_key(1.0, 0.0, 0.0, 0.0, 0.0),
                    ],
                },
                {
                    "name": "w_shadow_wisps_body_4x4",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_shadow_wisps",
                    "meshId": "",
                    "blendMode": "DarkInk",
                    "shaderMode": "DarkInk",
                    "colorMode": "Tint",
                    "texDiv": [4, 4],
                    "birthRate": 28.0,
                    "burstCount": 10,
                    "lifetime": 0.95,
                    "spawnShape": "Cylinder",
                    "spawnExtents": [0.48, 0.75, 0.48],
                    "localOffset": [0.0, 0.62, 0.0],
                    "velocity": [0.0, 1.55, 0.0],
                    "velocityRandom": [0.38, 0.45, 0.38],
                    "acceleration": [0.0, 0.35, 0.0],
                    "spinDeg": [0.0, 0.0, 65.0],
                    "scaleKeys": [mk_skey(0.0, 0.95, 1.15, 0.95), mk_skey(0.55, 1.45, 1.75, 1.45), mk_skey(1.0, 1.75, 2.05, 1.75)],
                    "colorKeys": [
                        mk_key(0.0, 0.0, 0.0, 0.0, 0.0),
                        mk_key(0.18, 0.0, 0.0, 0.0, 0.98),
                        mk_key(0.75, 0.0, 0.0, 0.0, 0.84),
                        mk_key(1.0, 0.0, 0.0, 0.0, 0.0),
                    ],
                },
                {
                    "name": "w_shadow_crimson_embers_4x4",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_shadow_wisps",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [4, 4],
                    "birthRate": 10.0,
                    "burstCount": 4,
                    "lifetime": 0.78,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [0.58, 0.15, 0.58],
                    "localOffset": [0.0, 0.24, 0.0],
                    "velocity": [0.0, 1.25, 0.0],
                    "velocityRandom": [0.28, 0.32, 0.28],
                    "spinDeg": [0.0, 0.0, -55.0],
                    "scaleKeys": [mk_skey(0.0, 0.68, 0.82, 0.68), mk_skey(1.0, 1.20, 1.45, 1.20)],
                    "colorKeys": [
                        mk_key(0.0, 0.42, 0.02, 0.05, 0.0),
                        mk_key(0.25, 0.48, 0.02, 0.05, 0.68),
                        mk_key(1.0, 0.16, 0.01, 0.02, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # ZED — 13. E SHADOW SLASH (Zed_Base_E_cas — FULL 2.85m 360° DEEP-CRIMSON SWEEP ON INK-BLACK SMOKE!)
        # =====================================================================
        {
            "id": "zed_e_slash",
            "champion": "Zed",
            "skill": "E Shadow Slash",
            "looping": False,
            "duration": 0.46,
            "source": verify_riot_source("Zed_Base_E_cas", [
                "Slash2 (zed_e_slash 360°)", "Slash (zed_e_wisps 360°)", "ShadowWisps", "darkwave"
            ]),
            "emitters": [
                {
                    "name": "e_slash_crimson_ring_360",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "zed_e_slash",
                    "meshId": "zed_e_ring360",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "uvScroll": [1.8, 0.0],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.34,
                    "localOffset": [0.0, 0.84, 0.0],
                    "spinDeg": [0.0, -980.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 2.35, 1.05, 2.35), mk_skey(0.32, 2.85, 1.10, 2.85), mk_skey(1.0, 2.95, 1.00, 2.95)],
                    "colorKeys": [
                        mk_key(0.0, 0.96, 0.16, 0.24, 0.98),
                        mk_key(0.45, 0.72, 0.07, 0.14, 0.92),
                        mk_key(1.0, 0.22, 0.02, 0.05, 0.0),
                    ],
                },
                {
                    "name": "e_slash_shadow_ink_ring_360",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "textureSlot": "zed_e_wisps",
                    "meshId": "zed_e_ring360",
                    "blendMode": "DarkInk",
                    "shaderMode": "DarkInk",
                    "colorMode": "Tint",
                    "erosion": 0.08,
                    "erosionSoftness": 0.14,
                    "texDiv": [1, 1],
                    "uvScroll": [1.2, 0.0],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.44,
                    "localOffset": [0.0, 0.74, 0.0],
                    "localEuler": [0.0, 55.0, 0.0],
                    "spinDeg": [0.0, -760.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 2.60, 1.25, 2.60), mk_skey(0.40, 3.05, 1.30, 3.05), mk_skey(1.0, 3.15, 1.15, 3.15)],
                    "colorKeys": [
                        mk_key(0.0, 0.0, 0.0, 0.0, 0.94),
                        mk_key(0.55, 0.0, 0.0, 0.0, 0.78),
                        mk_key(1.0, 0.0, 0.0, 0.0, 0.0),
                    ],
                },
                {
                    "name": "e_ground_darkwave",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "zed_w_groundshadow",
                    "meshId": "",
                    "blendMode": "DarkInk",
                    "shaderMode": "DarkInk",
                    "colorMode": "Tint",
                    "texDiv": [1, 2],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.46,
                    "localOffset": [0.0, 0.06, 0.0],
                    "spinDeg": [0.0, -240.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 3.8, 1.0, 3.8), mk_skey(0.35, 5.9, 1.0, 5.9), mk_skey(1.0, 6.2, 1.0, 6.2)],
                    "colorKeys": [
                        mk_key(0.0, 0.0, 0.0, 0.0, 0.78),
                        mk_key(0.60, 0.0, 0.0, 0.0, 0.62),
                        mk_key(1.0, 0.0, 0.0, 0.0, 0.0),
                    ],
                },
                {
                    "name": "e_darkwave_inner_ink",
                    "binEmitter": "darkwave",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "textureSlot": "zed_darkwave_ball",
                    "meshId": "",
                    "blendMode": "DarkInk",
                    "shaderMode": "DarkInk",
                    "colorMode": "Tint",
                    "erosion": 0.08,
                    "erosionSoftness": 0.20,
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.52,
                    "localOffset": [0.0, 0.065, 0.0],
                    "spinDeg": [0.0, -180.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 3.2, 1.0, 3.2), mk_skey(0.35, 5.2, 1.0, 5.2), mk_skey(1.0, 5.5, 1.0, 5.5)],
                    "colorKeys": [
                        mk_key(0.0, 0.0, 0.0, 0.0, 0.88),
                        mk_key(0.55, 0.0, 0.0, 0.0, 0.72),
                        mk_key(1.0, 0.0, 0.0, 0.0, 0.0),
                    ],
                },
                {
                    "name": "e_shadow_wisps_inner_4x4",
                    "binEmitter": "ShadowWisps",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_shadow_wisps",
                    "meshId": "",
                    "blendMode": "DarkInk",
                    "shaderMode": "DarkInk",
                    "colorMode": "Tint",
                    "texDiv": [4, 4],
                    "birthRate": 0.0,
                    "burstCount": 14,
                    "lifetime": 0.52,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [1.35, 0.20, 1.35],
                    "localOffset": [0.0, 0.62, 0.0],
                    "velocity": [0.0, 0.55, 0.0],
                    "velocityRandom": [1.1, 0.35, 1.1],
                    "spinDeg": [0.0, 0.0, -140.0],
                    "scaleKeys": [mk_skey(0.0, 1.15, 1.15, 1.15), mk_skey(1.0, 1.85, 1.85, 1.85)],
                    "colorKeys": [
                        mk_key(0.0, 0.0, 0.0, 0.0, 0.96),
                        mk_key(0.65, 0.0, 0.0, 0.0, 0.76),
                        mk_key(1.0, 0.0, 0.0, 0.0, 0.0),
                    ],
                },
                {
                    "name": "e_shadow_wisps_ring_4x4",
                    "binEmitter": "ShadowWisps",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_shadow_wisps",
                    "meshId": "",
                    "blendMode": "DarkInk",
                    "shaderMode": "DarkInk",
                    "colorMode": "Tint",
                    "texDiv": [4, 4],
                    "birthRate": 0.0,
                    "burstCount": 20,
                    "lifetime": 0.50,
                    "spawnShape": "RingXZ",
                    "spawnExtents": [2.45, 0.25, 2.45],
                    "localOffset": [0.0, 0.68, 0.0],
                    "velocity": [0.0, 0.65, 0.0],
                    "velocityRandom": [1.5, 0.45, 1.5],
                    "spinDeg": [0.0, 0.0, 160.0],
                    "scaleKeys": [mk_skey(0.0, 1.25, 1.25, 1.25), mk_skey(1.0, 1.95, 1.95, 1.95)],
                    "colorKeys": [
                        mk_key(0.0, 0.0, 0.0, 0.0, 0.96),
                        mk_key(0.65, 0.0, 0.0, 0.0, 0.74),
                        mk_key(1.0, 0.0, 0.0, 0.0, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # ZED — 14. R DEATH MARK (Zed_Base_R_tar_TargetMarker — DEEP CRIMSON & INK-BLACK X, ZERO PINK!)
        # =====================================================================
        {
            "id": "zed_r_mark",
            "champion": "Zed",
            "skill": "R Death Mark",
            "looping": True,
            "duration": 3.0,
            "source": verify_riot_source("Zed_Base_R_tar_TargetMarker", [
                "SlashAlpha1", "SlashAlpha2", "Slash1", "Slash2", "ShadowWispsVert", "Zed_R_Marker"
            ]),
            "emitters": [
                {
                    "name": "r_slash_alpha_diag1",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_r_mark_alpha",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 2.4,
                    "burstCount": 1,
                    "lifetime": 0.52,
                    "localOffset": [0.0, 1.25, 0.0],
                    "localEuler": [0.0, 0.0, 45.0],
                    "scaleKeys": [mk_skey(0.0, 0.85, 2.85, 0.85), mk_skey(0.5, 0.92, 3.00, 0.92), mk_skey(1.0, 0.85, 2.85, 0.85)],
                    "colorKeys": [
                        mk_key(0.0, 0.14, 0.01, 0.03, 0.96),
                        mk_key(0.5, 0.28, 0.02, 0.04, 0.98),
                        mk_key(1.0, 0.14, 0.01, 0.03, 0.96),
                    ],
                },
                {
                    "name": "r_slash_alpha_diag2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_r_mark_alpha",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 2.4,
                    "burstCount": 1,
                    "lifetime": 0.52,
                    "localOffset": [0.0, 1.25, 0.0],
                    "localEuler": [0.0, 0.0, -45.0],
                    "scaleKeys": [mk_skey(0.0, 0.85, 2.85, 0.85), mk_skey(0.5, 0.92, 3.00, 0.92), mk_skey(1.0, 0.85, 2.85, 0.85)],
                    "colorKeys": [
                        mk_key(0.0, 0.14, 0.01, 0.03, 0.96),
                        mk_key(0.5, 0.28, 0.02, 0.04, 0.98),
                        mk_key(1.0, 0.14, 0.01, 0.03, 0.96),
                    ],
                },
                {
                    "name": "r_crimson_core_diag1",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_r_mark_slice",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 2.4,
                    "burstCount": 1,
                    "lifetime": 0.52,
                    "localOffset": [0.0, 1.25, 0.0],
                    "localEuler": [0.0, 0.0, 45.0],
                    "scaleKeys": [mk_skey(0.0, 0.44, 2.65, 0.44), mk_skey(0.5, 0.50, 2.80, 0.50), mk_skey(1.0, 0.44, 2.65, 0.44)],
                    "colorKeys": [
                        mk_key(0.0, 0.86, 0.03, 0.05, 0.98),
                        mk_key(0.5, 0.96, 0.05, 0.07, 1.0),
                        mk_key(1.0, 0.86, 0.03, 0.05, 0.98),
                    ],
                },
                {
                    "name": "r_crimson_core_diag2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_r_mark_slice",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 2.4,
                    "burstCount": 1,
                    "lifetime": 0.52,
                    "localOffset": [0.0, 1.25, 0.0],
                    "localEuler": [0.0, 0.0, -45.0],
                    "scaleKeys": [mk_skey(0.0, 0.44, 2.65, 0.44), mk_skey(0.5, 0.50, 2.80, 0.50), mk_skey(1.0, 0.44, 2.65, 0.44)],
                    "colorKeys": [
                        mk_key(0.0, 0.86, 0.03, 0.05, 0.98),
                        mk_key(0.5, 0.96, 0.05, 0.07, 1.0),
                        mk_key(1.0, 0.86, 0.03, 0.05, 0.98),
                    ],
                },
                {
                    "name": "r_overhead_marker_spin",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_r_shuriken_head",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 2.4,
                    "burstCount": 1,
                    "lifetime": 0.52,
                    "localOffset": [0.0, 2.55, 0.0],
                    "spinDeg": [0.0, 0.0, 420.0],
                    "scaleKeys": [mk_skey(0.0, 0.96, 0.96, 0.96), mk_skey(0.5, 1.06, 1.06, 1.06), mk_skey(1.0, 0.96, 0.96, 0.96)],
                    "colorKeys": [
                        mk_key(0.0, 0.95, 0.14, 0.16, 0.98),
                        mk_key(1.0, 0.95, 0.14, 0.16, 0.98),
                    ],
                },
                {
                    "name": "r_mark_shadow_wisps_4x4",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_shadow_wisps",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [4, 4],
                    "birthRate": 18.0,
                    "burstCount": 6,
                    "lifetime": 0.58,
                    "spawnShape": "Cylinder",
                    "spawnExtents": [0.58, 0.85, 0.58],
                    "localOffset": [0.0, 1.05, 0.0],
                    "velocity": [0.0, 1.2, 0.0],
                    "velocityRandom": [0.38, 0.38, 0.38],
                    "spinDeg": [0.0, 0.0, 90.0],
                    "scaleKeys": [mk_skey(0.0, 0.88, 0.88, 0.88), mk_skey(1.0, 1.48, 1.48, 1.48)],
                    "colorKeys": [
                        mk_key(0.0, 0.04, 0.01, 0.03, 0.0),
                        mk_key(0.25, 0.04, 0.01, 0.03, 0.90),
                        mk_key(1.0, 0.02, 0.01, 0.02, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # ZED — 15. R DETONATION POP (Zed_Base_R_Tar_pop_Kill)
        # =====================================================================
        {
            "id": "zed_r_detonate",
            "champion": "Zed",
            "skill": "R Death Mark Pop",
            "looping": False,
            "duration": 0.65,
            "source": verify_riot_source("Zed_Base_R_Tar_pop_Kill", [
                "Burst2", "Burst3", "Blood2", "Flare"
            ]),
            "emitters": [
                {
                    "name": "r_pop_shadow_bubble",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_r_forcebubble",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 2,
                    "lifetime": 0.34,
                    "localOffset": [0.0, 1.05, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.9, 0.9, 0.9), mk_skey(0.4, 2.45, 2.45, 2.45), mk_skey(1.0, 2.9, 2.9, 2.9)],
                    "colorKeys": [
                        mk_key(0.0, 0.05, 0.01, 0.03, 0.92),
                        mk_key(0.55, 0.14, 0.01, 0.03, 0.72),
                        mk_key(1.0, 0.04, 0.01, 0.02, 0.0),
                    ],
                },
                {
                    "name": "r_pop_crimson_nova",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_r_blast_nova",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 2,
                    "lifetime": 0.28,
                    "localOffset": [0.0, 1.05, 0.0],
                    "spinDeg": [0.0, 0.0, 240.0],
                    "scaleKeys": [mk_skey(0.0, 0.8, 0.8, 0.8), mk_skey(1.0, 2.6, 2.6, 2.6)],
                    "colorKeys": [
                        mk_key(0.0, 0.85, 0.03, 0.05, 0.96),
                        mk_key(1.0, 0.36, 0.01, 0.03, 0.0),
                    ],
                },
                {
                    "name": "r_pop_shadow_wisps_4x4",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_shadow_wisps",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [4, 4],
                    "birthRate": 0.0,
                    "burstCount": 14,
                    "lifetime": 0.56,
                    "spawnShape": "Sphere",
                    "spawnExtents": [0.55, 0.55, 0.55],
                    "localOffset": [0.0, 1.05, 0.0],
                    "velocity": [0.0, 1.2, 0.0],
                    "velocityRandom": [3.5, 2.4, 3.5],
                    "spinDeg": [0.0, 0.0, 180.0],
                    "scaleKeys": [mk_skey(0.0, 0.72, 0.72, 0.72), mk_skey(1.0, 1.55, 1.55, 1.55)],
                    "colorKeys": [
                        mk_key(0.0, 0.04, 0.01, 0.03, 0.92),
                        mk_key(1.0, 0.02, 0.01, 0.02, 0.0),
                    ],
                },
                {
                    "name": "r_pop_deep_red_drops_4x4",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "zed_r_blood_drops",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [4, 4],
                    "birthRate": 0.0,
                    "burstCount": 12,
                    "lifetime": 0.45,
                    "spawnShape": "Sphere",
                    "spawnExtents": [0.35, 0.35, 0.35],
                    "localOffset": [0.0, 1.05, 0.0],
                    "velocity": [0.0, 2.0, 0.0],
                    "velocityRandom": [4.2, 2.6, 4.2],
                    "acceleration": [0.0, -7.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 0.55, 0.55, 0.55), mk_skey(1.0, 0.95, 0.95, 0.95)],
                    "colorKeys": [
                        mk_key(0.0, 0.72, 0.02, 0.04, 0.95),
                        mk_key(1.0, 0.24, 0.01, 0.02, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # YASUO — 16. Q1 STEEL TEMPEST THRUST (Yasuo_Base_Q_windstrike — Cast-Direction Locked + yasuo_q2_swirl.scb!)
        # =====================================================================
        {
            "id": "yasuo_q1_thrust",
            "champion": "Yasuo",
            "skill": "Q1 Steel Tempest",
            "looping": False,
            "duration": 0.48,
            "source": verify_riot_source("Yasuo_Base_Q_windstrike", [
                "Yasuo_Q_sword", "Yasuo_Q_sword_sub", "Yasuo_base_Q_second_swirl", "Yasuo_Q_smoke", "Yasuo_Q_indicator"
            ]),
            "emitters": [
                {
                    "name": "q1_swirl_cone_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "bindBone": "",
                    "textureSlot": "yasuo_q2_swirl_tex",
                    "meshId": "yasuo_q2_swirl",
                    "blendMode": "Additive",
                    "shaderMode": "MaskErosion",
                    "colorMode": "Tint",
                    "erosion": 0.16,
                    "erosionSoftness": 0.22,
                    "vFadeEdge": 0.18,
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, -2.4],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.36,
                    "localOffset": [0.0, 0.85, 2.35],
                    "spinDeg": [0.0, 0.0, 520.0],
                    "hdrBoost": 1.65,
                    "scaleKeys": [mk_skey(0.0, 1.35, 1.35, 4.4), mk_skey(0.35, 1.65, 1.65, 4.9), mk_skey(1.0, 1.10, 1.10, 5.05)],
                    "colorKeys": [
                        mk_key(0.0, 0.68, 0.94, 1.0, 0.82),
                        mk_key(0.55, 0.40, 0.82, 1.0, 0.62),
                        mk_key(1.0, 0.20, 0.62, 0.95, 0.0),
                    ],
                },
                {
                    "name": "q1_electric_blade_beam",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "bindBone": "",
                    "textureSlot": "yasuo_q1_sword",
                    "meshId": "",
                    "blendMode": "Additive",
                    "shaderMode": "Default",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.36,
                    "localOffset": [0.0, 0.85, 2.40],
                    "hdrBoost": 2.0,
                    "scaleKeys": [mk_skey(0.0, 1.55, 1.0, 4.5), mk_skey(0.35, 1.85, 1.0, 4.95), mk_skey(1.0, 0.85, 1.0, 5.10)],
                    "colorKeys": [
                        mk_key(0.0, 0.76, 0.96, 1.0, 0.98),
                        mk_key(0.55, 0.42, 0.82, 1.0, 0.86),
                        mk_key(1.0, 0.20, 0.60, 0.95, 0.0),
                    ],
                },
                {
                    "name": "q1_sword_sub_veil",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "bindBone": "",
                    "textureSlot": "yasuo_q1_sword_sub",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "shaderMode": "Default",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 0.42,
                    "localOffset": [0.0, 0.82, 2.35],
                    "scaleKeys": [mk_skey(0.0, 1.80, 1.0, 4.5), mk_skey(1.0, 2.10, 1.0, 5.0)],
                    "colorKeys": [
                        mk_key(0.0, 0.56, 0.86, 1.0, 0.68),
                        mk_key(1.0, 0.32, 0.68, 0.92, 0.0),
                    ],
                },
                {
                    "name": "q1_wind_smoke_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "bindBone": "",
                    "textureSlot": "yasuo_q1_smoke",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "birthRate": 0.0,
                    "burstCount": 8,
                    "lifetime": 0.46,
                    "spawnShape": "LineX",
                    "spawnExtents": [0.22, 0.12, 1.85],
                    "localOffset": [0.0, 0.85, 2.30],
                    "velocity": [0.0, 0.35, 3.8],
                    "velocityRandom": [0.8, 0.4, 1.4],
                    "scaleKeys": [mk_skey(0.0, 0.55, 0.55, 0.55), mk_skey(1.0, 1.25, 1.25, 1.25)],
                    "colorKeys": [
                        mk_key(0.0, 0.72, 0.92, 1.0, 0.72),
                        mk_key(1.0, 0.45, 0.80, 0.96, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # LEE SIN (ASU) — 17. Q2 RESONATING STRIKE DASH TRAIL (LeeSin_Base_Q_Dash_Trail + energyflame.scb!)
        # =====================================================================
        {
            "id": "leesin_q2_dash",
            "champion": "LeeSin",
            "skill": "Q2 Resonating Strike Dash",
            "looping": True,
            "duration": 0.65,
            "source": verify_riot_source("LeeSin_Base_Q_Dash_Trail", [
                "LeeSin_Base_Q_mis_01_energyflame.scb", "Base_Leesin_Q_Mis_Trail", "LeeSin_Base_Q_smokeTrail_02", "LeeSin_Base_Q_Mask_01"
            ]),
            "emitters": [
                {
                    "name": "q2_dash_energyflame_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "bindBone": "Chest",
                    "textureSlot": "leesin_q2_mask",
                    "meshId": "leesin_q2_energyflame",
                    "blendMode": "Additive",
                    "shaderMode": "MaskErosion",
                    "colorMode": "Tint",
                    "erosion": 0.24,
                    "erosionSoftness": 0.22,
                    "vFadeEdge": 0.22,
                    "texDiv": [1, 1],
                    "uvScroll": [0.0, -2.5],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.0, -0.25],
                    "spinDeg": [0.0, 0.0, 520.0],
                    "hdrBoost": 1.35,
                    "scaleKeys": [mk_skey(0.0, 0.78, 0.78, 1.85), mk_skey(1.0, 0.78, 0.78, 1.85)],
                    "colorKeys": [
                        mk_key(0.0, 0.26, 0.94, 0.88, 0.48),
                        mk_key(1.0, 0.26, 0.94, 0.88, 0.48),
                    ],
                },
                {
                    "name": "q2_dash_jade_ribbon",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "bindBone": "Chest",
                    "textureSlot": "leesin_q1_trail_helix",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "lifetime": 0.32,
                    "ribbonWidth": 1.15,
                    "ribbonSegments": 16,
                    "localOffset": [0.0, 0.0, 0.0],
                    "colorKeys": [
                        mk_key(0.0, 0.74, 1.0, 0.92, 0.95),
                        mk_key(0.6, 0.32, 0.88, 0.82, 0.52),
                        mk_key(1.0, 0.12, 0.62, 0.65, 0.0),
                    ],
                },
                {
                    "name": "q2_dash_smoke_ribbon",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "bindBone": "R_Foot",
                    "textureSlot": "leesin_q1_smoke_trail",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "lifetime": 0.36,
                    "ribbonWidth": 1.25,
                    "ribbonSegments": 16,
                    "localOffset": [0.0, 0.0, 0.0],
                    "colorKeys": [
                        mk_key(0.0, 0.56, 0.94, 0.86, 0.62),
                        mk_key(1.0, 0.20, 0.65, 0.62, 0.0),
                    ],
                },
                {
                    "name": "q2_dash_flecks",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "bindBone": "Chest",
                    "textureSlot": "leesin_q1_flecks",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [2, 2],
                    "birthRate": 36.0,
                    "burstCount": 6,
                    "lifetime": 0.30,
                    "spawnShape": "Sphere",
                    "spawnExtents": [0.42, 0.42, 0.42],
                    "velocityRandom": [1.8, 1.2, 1.8],
                    "scaleKeys": [mk_skey(0.0, 0.42, 0.42, 0.42), mk_skey(1.0, 0.12, 0.12, 0.12)],
                    "colorKeys": [
                        mk_key(0.0, 0.86, 1.0, 0.95, 0.95),
                        mk_key(1.0, 0.28, 0.85, 0.78, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # LEE SIN (ASU) — 18. W2 IRON WILL ARMOR (LeeSin_Base_W_IronWill_Armor)
        # =====================================================================
        {
            "id": "leesin_w2_ironwill",
            "champion": "LeeSin",
            "skill": "W2 Iron Will",
            "looping": True,
            "duration": 3.5,
            "source": verify_riot_source("LeeSin_Base_W_IronWill_Armor", [
                "LeeSin_Base_Q_Waves", "LeeSin_Base_W_trail", "LeeSin_Base_Ground_Impact_Lights"
            ]),
            "emitters": [
                {
                    "name": "w2_ironwill_floor_ring",
                    "kind": "Particle",
                    "orientation": "GroundAligned",
                    "bindBone": "Root",
                    "textureSlot": "leesin_w2_ring",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 2.2,
                    "burstCount": 1,
                    "lifetime": 0.85,
                    "localOffset": [0.0, 0.08, 0.0],
                    "spinDeg": [0.0, 72.0, 0.0],
                    "scaleKeys": [mk_skey(0.0, 2.25, 1.0, 2.25), mk_skey(1.0, 2.45, 1.0, 2.45)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.82, 0.35, 0.88),
                        mk_key(0.65, 0.98, 0.62, 0.18, 0.72),
                        mk_key(1.0, 0.90, 0.42, 0.10, 0.0),
                    ],
                },
                {
                    "name": "w2_ironwill_waves",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "bindBone": "Chest",
                    "textureSlot": "leesin_w2_waves",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 14.0,
                    "burstCount": 4,
                    "lifetime": 0.55,
                    "spawnShape": "Cylinder",
                    "spawnExtents": [0.68, 0.85, 0.68],
                    "velocity": [0.0, 1.4, 0.0],
                    "orbitSpeedDeg": 160.0,
                    "scaleKeys": [mk_skey(0.0, 0.68, 0.68, 0.68), mk_skey(1.0, 1.05, 1.05, 1.05)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.86, 0.42, 0.0),
                        mk_key(0.35, 1.0, 0.72, 0.24, 0.82),
                        mk_key(1.0, 0.92, 0.44, 0.10, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # LEE SIN (ASU) — 19. PASSIVE FLURRY HANDS (LeeSin_Base_P_Buf_L + _R — L_Hand / R_Hand!)
        # =====================================================================
        {
            "id": "leesin_passive_flurry",
            "champion": "LeeSin",
            "skill": "Passive Flurry Hands",
            "looping": True,
            "duration": 3.0,
            "source": verify_riot_source("LeeSin_Base_P_Buf_L", [
                "Leesin_Base_VFX_Passive_Hands", "LeeSin_Base_R_Glow_01", "Leesin_Base_Z_Trail_Soft"
            ]),
            "emitters": [
                {
                    "name": "p_flurry_body_mesh",
                    "kind": "Mesh3D",
                    "orientation": "Mesh3D",
                    "bindBone": "Chest",
                    "textureSlot": "leesin_q1_trail_soft",
                    "meshId": "leesin_p_flurry_mesh",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "uvScroll": [0.8, 0.0],
                    "birthRate": 0.0,
                    "burstCount": 1,
                    "lifetime": 99.0,
                    "localOffset": [0.0, 0.0, 0.0],
                    "spinDeg": [0.0, 260.0, 0.0],
                    "hdrBoost": 1.8,
                    "scaleKeys": [mk_skey(0.0, 0.92, 0.92, 0.92), mk_skey(1.0, 0.92, 0.92, 0.92)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.80, 0.30, 0.62),
                        mk_key(1.0, 1.0, 0.80, 0.30, 0.62),
                    ],
                },
                {
                    "name": "p_flurry_left_hand_flame",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "bindBone": "L_Hand",
                    "textureSlot": "leesin_p_hands",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 16.0,
                    "burstCount": 2,
                    "lifetime": 0.34,
                    "velocity": [0.0, 0.75, 0.0],
                    "velocityRandom": [0.28, 0.25, 0.28],
                    "spinDeg": [0.0, 0.0, 140.0],
                    "scaleKeys": [mk_skey(0.0, 0.48, 0.48, 0.48), mk_skey(1.0, 0.78, 0.78, 0.78)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.90, 0.45, 0.96),
                        mk_key(0.55, 1.0, 0.58, 0.15, 0.78),
                        mk_key(1.0, 0.90, 0.30, 0.05, 0.0),
                    ],
                },
                {
                    "name": "p_flurry_right_hand_flame",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "bindBone": "R_Hand",
                    "textureSlot": "leesin_p_hands",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 16.0,
                    "burstCount": 2,
                    "lifetime": 0.34,
                    "velocity": [0.0, 0.75, 0.0],
                    "velocityRandom": [0.28, 0.25, 0.28],
                    "spinDeg": [0.0, 0.0, -140.0],
                    "scaleKeys": [mk_skey(0.0, 0.48, 0.48, 0.48), mk_skey(1.0, 0.78, 0.78, 0.78)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.90, 0.45, 0.96),
                        mk_key(0.55, 1.0, 0.58, 0.15, 0.78),
                        mk_key(1.0, 0.90, 0.30, 0.05, 0.0),
                    ],
                },
                {
                    "name": "p_flurry_left_hand_glow",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "bindBone": "L_Hand",
                    "textureSlot": "leesin_p_glow",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 8.0,
                    "burstCount": 1,
                    "lifetime": 0.38,
                    "scaleKeys": [mk_skey(0.0, 0.52, 0.52, 0.52), mk_skey(1.0, 0.68, 0.68, 0.68)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.76, 0.25, 0.85),
                        mk_key(1.0, 1.0, 0.42, 0.08, 0.0),
                    ],
                },
                {
                    "name": "p_flurry_right_hand_glow",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "bindBone": "R_Hand",
                    "textureSlot": "leesin_p_glow",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 8.0,
                    "burstCount": 1,
                    "lifetime": 0.38,
                    "scaleKeys": [mk_skey(0.0, 0.52, 0.52, 0.52), mk_skey(1.0, 0.68, 0.68, 0.68)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.76, 0.25, 0.85),
                        mk_key(1.0, 1.0, 0.42, 0.08, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # MAP11 — 20. STONE BRAZIER FIRE (Sru_braziers_fire_temp — 5 REAL EMITTERS!)
        # =====================================================================
        {
            "id": "sru_brazier_fire",
            "champion": "Map11",
            "skill": "Stone Brazier Fire",
            "looping": True,
            "duration": 999.0,
            "source": verify_riot_source("Sru_braziers_fire_temp", [
                "Fire", "baseGlow", "sparks", "Smoke", "FireGlow"
            ]),
            "emitters": [
                {
                    "name": "brazier_flame_4x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "sru_brazier_flame",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [4, 2],
                    "birthRate": 9.0,
                    "burstCount": 2,
                    "lifetime": 0.60,
                    "spawnShape": "Sphere",
                    "spawnExtents": [0.16, 0.08, 0.16],
                    "localOffset": [0.0, 0.22, 0.0],
                    "velocity": [0.0, 0.85, 0.0],
                    "velocityRandom": [0.18, 0.20, 0.18],
                    "scaleKeys": [mk_skey(0.0, 0.72, 0.88, 0.72), mk_skey(0.45, 0.96, 1.24, 0.96), mk_skey(1.0, 0.48, 0.72, 0.48)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.90, 0.56, 0.92),
                        mk_key(0.55, 1.0, 0.62, 0.20, 0.88),
                        mk_key(1.0, 0.92, 0.30, 0.06, 0.0),
                    ],
                },
                {
                    "name": "brazier_base_glow",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "sru_brazier_baseglow",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 2.2,
                    "burstCount": 1,
                    "lifetime": 0.95,
                    "localOffset": [0.0, 0.12, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.15, 1.15, 1.15), mk_skey(0.5, 1.32, 1.32, 1.32), mk_skey(1.0, 1.10, 1.10, 1.10)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.68, 0.22, 0.42),
                        mk_key(0.5, 1.0, 0.58, 0.18, 0.56),
                        mk_key(1.0, 0.96, 0.42, 0.10, 0.0),
                    ],
                },
                {
                    "name": "brazier_fire_glow",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "sru_brazier_glow",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 1.6,
                    "burstCount": 1,
                    "lifetime": 1.25,
                    "localOffset": [0.0, 0.26, 0.0],
                    "scaleKeys": [mk_skey(0.0, 1.55, 1.55, 1.55), mk_skey(0.5, 1.78, 1.78, 1.78), mk_skey(1.0, 1.50, 1.50, 1.50)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.62, 0.16, 0.28),
                        mk_key(0.5, 1.0, 0.54, 0.12, 0.36),
                        mk_key(1.0, 0.92, 0.34, 0.06, 0.0),
                    ],
                },
                {
                    "name": "brazier_sparks_2x2",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "sru_brazier_ash",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [2, 2],
                    "birthRate": 4.5,
                    "burstCount": 1,
                    "lifetime": 1.15,
                    "spawnShape": "Sphere",
                    "spawnExtents": [0.22, 0.10, 0.22],
                    "localOffset": [0.0, 0.35, 0.0],
                    "velocity": [0.0, 1.35, 0.0],
                    "velocityRandom": [0.45, 0.45, 0.45],
                    "scaleKeys": [mk_skey(0.0, 0.24, 0.24, 0.24), mk_skey(1.0, 0.08, 0.08, 0.08)],
                    "colorKeys": [
                        mk_key(0.0, 1.0, 0.85, 0.42, 0.95),
                        mk_key(1.0, 1.0, 0.42, 0.08, 0.0),
                    ],
                },
                {
                    "name": "brazier_smoke_dust",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "sru_brazier_dust",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "Tint",
                    "texDiv": [1, 1],
                    "birthRate": 2.4,
                    "burstCount": 1,
                    "lifetime": 1.45,
                    "localOffset": [0.0, 0.55, 0.0],
                    "velocity": [0.0, 0.72, 0.0],
                    "velocityRandom": [0.22, 0.18, 0.22],
                    "scaleKeys": [mk_skey(0.0, 0.55, 0.55, 0.55), mk_skey(1.0, 1.25, 1.25, 1.25)],
                    "colorKeys": [
                        mk_key(0.0, 0.18, 0.16, 0.16, 0.0),
                        mk_key(0.35, 0.20, 0.18, 0.18, 0.24),
                        mk_key(1.0, 0.16, 0.15, 0.16, 0.0),
                    ],
                },
            ],
        },

        # =====================================================================
        # MAP11 — 21..24. AUTHENTIC MINION RANGED & SIEGE MISSILES (map11.bin)
        # =====================================================================
        {
            "id": "minion_order_ranged_mis",
            "champion": "Map11",
            "skill": "Order Caster Minion Bolt",
            "looping": True,
            "duration": 2.0,
            "source": verify_riot_source("SRU_OrderMinionRanged_Base_BA_Mis", ["MoteStreak", "LightStreakHIGH"]),
            "emitters": [
                {
                    "name": "order_ranged_core",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "minion_order_mis",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 14.0,
                    "burstCount": 1,
                    "lifetime": 0.16,
                    "scaleKeys": [mk_skey(0.0, 0.52, 0.52, 0.52), mk_skey(1.0, 0.24, 0.24, 0.24)],
                    "colorKeys": [mk_key(0.0, 0.72, 0.94, 1.0, 0.98), mk_key(1.0, 0.30, 0.72, 1.0, 0.0)],
                },
                {
                    "name": "order_ranged_trail",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "textureSlot": "minion_order_mis",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "lifetime": 0.18,
                    "ribbonWidth": 0.34,
                    "ribbonSegments": 10,
                    "colorKeys": [mk_key(0.0, 0.55, 0.88, 1.0, 0.90), mk_key(1.0, 0.18, 0.55, 0.95, 0.0)],
                },
            ],
        },
        {
            "id": "minion_chaos_ranged_mis",
            "champion": "Map11",
            "skill": "Chaos Caster Minion Bolt",
            "looping": True,
            "duration": 2.0,
            "source": verify_riot_source("SRU_ChaosMinionRanged_Base_BA_Mis", ["MoteStreak", "LightStreakHIGH"]),
            "emitters": [
                {
                    "name": "chaos_ranged_core",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "minion_chaos_mis",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 14.0,
                    "burstCount": 1,
                    "lifetime": 0.16,
                    "scaleKeys": [mk_skey(0.0, 0.52, 0.52, 0.52), mk_skey(1.0, 0.24, 0.24, 0.24)],
                    "colorKeys": [mk_key(0.0, 1.0, 0.56, 0.44, 0.98), mk_key(1.0, 0.92, 0.20, 0.18, 0.0)],
                },
                {
                    "name": "chaos_ranged_trail",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "textureSlot": "minion_chaos_mis",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "lifetime": 0.18,
                    "ribbonWidth": 0.34,
                    "ribbonSegments": 10,
                    "colorKeys": [mk_key(0.0, 1.0, 0.42, 0.34, 0.90), mk_key(1.0, 0.82, 0.12, 0.14, 0.0)],
                },
            ],
        },
        {
            "id": "minion_order_siege_mis",
            "champion": "Map11",
            "skill": "Order Siege Cannonball",
            "looping": True,
            "duration": 2.0,
            "source": verify_riot_source("SRU_OrderMinionSiege_Base_SRU_Order_CanM_BA1", ["Circle", "Sparks", "Trail1"]),
            "emitters": [
                {
                    "name": "order_siege_glow",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "minion_order_siege_glow",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 16.0,
                    "burstCount": 1,
                    "lifetime": 0.18,
                    "scaleKeys": [mk_skey(0.0, 0.68, 0.68, 0.68), mk_skey(1.0, 0.32, 0.32, 0.32)],
                    "colorKeys": [mk_key(0.0, 0.72, 0.92, 1.0, 0.98), mk_key(1.0, 0.32, 0.72, 1.0, 0.0)],
                },
                {
                    "name": "order_siege_trail",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "textureSlot": "minion_order_siege_trail",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "lifetime": 0.22,
                    "ribbonWidth": 0.42,
                    "ribbonSegments": 10,
                    "colorKeys": [mk_key(0.0, 0.64, 0.88, 1.0, 0.82), mk_key(1.0, 0.24, 0.56, 0.95, 0.0)],
                },
            ],
        },
        {
            "id": "minion_chaos_siege_mis",
            "champion": "Map11",
            "skill": "Chaos Siege Cannonball",
            "looping": True,
            "duration": 2.0,
            "source": verify_riot_source("SRU_ChaosMinionSiege_Base_SRU_Chaos_CanM_BA1", ["Circle", "Violet", "Trail1"]),
            "emitters": [
                {
                    "name": "chaos_siege_glow",
                    "kind": "Particle",
                    "orientation": "Billboard",
                    "textureSlot": "minion_chaos_siege_glow",
                    "meshId": "",
                    "blendMode": "Additive",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "birthRate": 16.0,
                    "burstCount": 1,
                    "lifetime": 0.18,
                    "scaleKeys": [mk_skey(0.0, 0.68, 0.68, 0.68), mk_skey(1.0, 0.32, 0.32, 0.32)],
                    "colorKeys": [mk_key(0.0, 1.0, 0.58, 0.36, 0.98), mk_key(1.0, 0.92, 0.22, 0.14, 0.0)],
                },
                {
                    "name": "chaos_siege_trail",
                    "kind": "RibbonTrail",
                    "orientation": "RibbonTrail",
                    "textureSlot": "minion_chaos_siege_trail",
                    "meshId": "",
                    "blendMode": "AlphaBlend",
                    "colorMode": "FullColor",
                    "texDiv": [1, 1],
                    "lifetime": 0.22,
                    "ribbonWidth": 0.42,
                    "ribbonSegments": 10,
                    "colorKeys": [mk_key(0.0, 1.0, 0.48, 0.32, 0.82), mk_key(1.0, 0.82, 0.14, 0.12, 0.0)],
                },
            ],
        },
    ]

    enrich_emitters_from_riot_bin(systems, raw_systems)
    return systems


def _read_bin_vec2(val) -> list[float] | None:
    if isinstance(val, (list, tuple)) and len(val) >= 2:
        return [round(float(val[0]), 3), round(float(val[1]), 3)]
    if isinstance(val, dict):
        cv = val.get("constantValue")
        if isinstance(cv, (list, tuple)) and len(cv) >= 2:
            return [round(float(cv[0]), 3), round(float(cv[1]), 3)]
    return None


def _read_bin_scalar_keys(val) -> list[tuple[float, float]]:
    out: list[tuple[float, float]] = []
    if isinstance(val, dict):
        dyn = val.get("dynamics")
        if isinstance(dyn, dict):
            times = dyn.get("times") or []
            values = dyn.get("values") or []
            for t, v in zip(times, values):
                if isinstance(v, (int, float)):
                    out.append((round(max(0.0, min(1.0, float(t))), 3), float(v)))
                elif isinstance(v, (list, tuple)) and v and isinstance(v[0], (int, float)):
                    out.append((round(max(0.0, min(1.0, float(t))), 3), float(v[0])))
    return out


def _normalize_keyframe_range(keys: list[dict], kind: str) -> list[dict]:
    """Ensure every keyframe list spans the full normalized lifetime [0.0 -> 1.0]."""
    if not keys:
        return [mk_key(0.0, 1.0, 1.0, 1.0, 1.0), mk_key(1.0, 1.0, 1.0, 1.0, 1.0)] if kind == "color" else [mk_skey(0.0, 1.0, 1.0, 1.0), mk_skey(1.0, 1.0, 1.0, 1.0)]
    ordered = sorted(keys, key=lambda k: float(k.get("t", 0.0)))
    if float(ordered[0]["t"]) > 0.001:
        first = dict(ordered[0])
        first["t"] = 0.0
        ordered.insert(0, first)
    if float(ordered[-1]["t"]) < 0.999:
        last = dict(ordered[-1])
        last["t"] = 1.0
        ordered.append(last)
    return ordered


def enrich_emitters_from_riot_bin(compiled_systems: list[dict], raw_systems: dict[str, dict]) -> None:
    """
    [PHIÊN 3/4] Read real uvScroll, erosion/alphaRef, and lifetime (0.0 -> 1.0) color/alpha/scale
    keyframes directly from Riot VfxEmitterDefinitionData when available in skin0.bin, and ensure
    every emitter exports normalized 0.0 -> 1.0 keyframes + explicit shaderMode/erosion/vFadeEdge.
    """
    bin_matched_count = 0
    for sys_item in compiled_systems:
        riot_name = (sys_item.get("source") or {}).get("riotSystem", "")
        raw_sys = raw_systems.get(riot_name.lower())
        raw_by_name: dict[str, dict] = {}
        raw_by_tex: dict[str, dict] = {}
        if isinstance(raw_sys, dict):
            all_ems = list(raw_sys.get("complexEmitterDefinitionData") or []) + list(
                raw_sys.get("simpleEmitterDefinitionData") or []
            )
            for re_em in all_ems:
                if not isinstance(re_em, dict):
                    continue
                ename = str(re_em.get("emitterName") or "").strip().lower()
                if ename:
                    raw_by_name[ename] = re_em
                etex = os.path.basename(str(re_em.get("texture") or re_em.get("textureName") or "")).lower()
                if etex and etex not in raw_by_tex:
                    raw_by_tex[etex] = re_em

        for em in sys_item.get("emitters", []):
            # Resolve explicit shaderMode if omitted
            if not em.get("shaderMode"):
                bm = str(em.get("blendMode") or "AlphaBlend")
                if bm.lower() in ("darkink", "premultiplied"):
                    em["shaderMode"] = "DarkInk"
                else:
                    em["shaderMode"] = "Default"

            # Find authentic matching VfxEmitterDefinitionData from skin0.bin
            raw_match = None
            bin_hint = str(em.get("binEmitter") or "").strip().lower()
            if bin_hint and bin_hint in raw_by_name:
                raw_match = raw_by_name[bin_hint]
            else:
                slot = str(em.get("textureSlot") or "")
                tex_cfg = AUTHENTIC_TEXTURES.get(slot)
                if tex_cfg:
                    tbase = os.path.basename(tex_cfg[1]).lower()
                    if tbase in raw_by_tex:
                        raw_match = raw_by_tex[tbase]

            if raw_match is not None:
                bin_matched_count += 1
                # 1) uvScroll from Riot bin if emitter did not explicitly scroll
                cur_scroll = em.get("uvScroll") or [0.0, 0.0]
                if abs(cur_scroll[0]) < 1e-4 and abs(cur_scroll[1]) < 1e-4:
                    bin_scroll = _read_bin_vec2(raw_match.get("uvScrollRate") or raw_match.get("uvScrollRateMult"))
                    if bin_scroll and (abs(bin_scroll[0]) > 1e-4 or abs(bin_scroll[1]) > 1e-4):
                        em["uvScroll"] = bin_scroll

                # 2) erosion / alphaRef from Riot bin when emitter has no explicit mode erosion override
                if "erosion" not in em:
                    raw_er = raw_match.get("alphaRef")
                    if raw_er is None:
                        raw_er = raw_match.get("erosion")
                    if isinstance(raw_er, (int, float)):
                        er_val = float(raw_er)
                        if er_val > 1.0:
                            er_val = min(0.40, er_val / 255.0)
                        elif er_val < 0.0:
                            er_val = 0.04
                        em["erosion"] = round(max(0.02, min(0.45, er_val)), 3)

                # 3) If bin has multi-keyframe alpha/scale curves and emitter only had a flat constant curve, apply real bin lifetime curve
                ef = extract_emitter_fields(raw_match)
                bin_ckeys = ef.get("colorKeys") or []
                if len(bin_ckeys) >= 2 and em.get("shaderMode") not in ("DarkInk", "DistortionOnly"):
                    existing_c = em.get("colorKeys") or []
                    if len(existing_c) <= 1:
                        em["colorKeys"] = bin_ckeys

                bin_scale_curve = _read_bin_scalar_keys(raw_match.get("scale0") or raw_match.get("birthScale0"))
                if len(bin_scale_curve) >= 2 and len(em.get("scaleKeys") or []) <= 1:
                    base_s = (em.get("scaleKeys") or [mk_skey(0.0, 1.0, 1.0, 1.0)])[0]
                    ref_v = max(1e-4, bin_scale_curve[0][1])
                    em["scaleKeys"] = [
                        mk_skey(t, base_s["x"] * (v / ref_v), base_s["y"] * (v / ref_v), base_s["z"] * (v / ref_v))
                        for t, v in bin_scale_curve
                    ]

            # Guarantee clean defaults & full [0.0 -> 1.0] keyframe coverage
            em.setdefault("uvScroll", [0.0, 0.0])
            em.setdefault("erosion", 0.04)
            em.setdefault("erosionSoftness", 0.14)
            em.setdefault("vFadeEdge", 0.0)
            em["colorKeys"] = _normalize_keyframe_range(em.get("colorKeys") or [], "color")
            em["scaleKeys"] = _normalize_keyframe_range(em.get("scaleKeys") or [], "scale")

    print(f"  [BIN-ENRICH] Enriched {bin_matched_count} compiled emitters directly from Riot VfxEmitterDefinitionData (0.0 -> 1.0 keyframes).")


# =============================================================================
# 5. SINGLE 2048x2048 ATLAS PACKER (STRICTLY 1 ATLAS, PADDING 4 PX) & MESH PACKER
# =============================================================================

def choose_tile_size(orig_w: int, orig_h: int, tex_div: list[int]) -> tuple[int, int]:
    cols, rows = max(1, tex_div[0]), max(1, tex_div[1])
    if cols * rows >= 16:
        return (256, 256)
    if cols * rows >= 4:
        return (256, 128) if cols > rows else ((128, 256) if rows > cols else (192, 192))
    aspect = orig_w / max(1.0, float(orig_h))
    if aspect >= 1.65:
        return (256, 128)
    if aspect <= 0.62:
        return (128, 256)
    if max(orig_w, orig_h) >= 512:
        return (160, 160)
    return (160, 160) if max(orig_w, orig_h) >= 256 else (128, 128)


def pack_all_atlases(tex_records: list[dict], atlas_size: int = 2048, pad: int = 4) -> tuple[dict, list[Path]]:
    # Include dual-channel seamless fBM noise tile at slot 0
    noise_im = ira.generate_seamless_noise_tile(256)
    items = [{
        "slotId": "__noise_dual_fbm",
        "image": noise_im,
        "w": 256,
        "h": 256,
        "texDiv": [1, 1],
        "blendMode": "AlphaBlend",
        "synthesizedAlpha": False,
        "riotPath": "procedural/seamless_dual_fbm_noise",
    }] + tex_records

    items.sort(key=lambda it: (0 if it["slotId"] == "__noise_dual_fbm" else 1, -it["h"], -it["w"], it["slotId"]))

    atlases: list[Image.Image] = []
    manifest_entries: dict[str, dict] = {}
    cur_atlas = Image.new("RGBA", (atlas_size, atlas_size), (0, 0, 0, 0))
    x, y, row_h = pad, pad, 0
    atlas_idx = 0

    for it in items:
        tw, th = it["w"], it["h"]
        if x + tw + pad > atlas_size:
            x = pad
            y += row_h + pad
            row_h = 0
        if y + th + pad > atlas_size:
            atlases.append(cur_atlas)
            atlas_idx += 1
            cur_atlas = Image.new("RGBA", (atlas_size, atlas_size), (0, 0, 0, 0))
            x, y, row_h = pad, pad, 0

        resized = it["image"].resize((tw, th), Image.Resampling.LANCZOS)
        cur_atlas.paste(resized, (x, y))
        # Edge-extrude 2px into padding to prevent mipmap/bilinear bleed
        arr = np.array(cur_atlas)
        for p in range(1, min(pad, 3) + 1):
            if y - p >= 0:
                arr[y - p, x : x + tw] = arr[y, x : x + tw]
            if y + th - 1 + p < atlas_size:
                arr[y + th - 1 + p, x : x + tw] = arr[y + th - 1, x : x + tw]
            if x - p >= 0:
                arr[y : y + th, x - p] = arr[y : y + th, x]
            if x + tw - 1 + p < atlas_size:
                arr[y : y + th, x + tw - 1 + p] = arr[y : y + th, x + tw - 1]
        cur_atlas = Image.fromarray(arr, "RGBA")

        # Unity UV origin is bottom-left
        u0 = (x + 0.5) / atlas_size
        v0 = 1.0 - (y + th - 0.5) / atlas_size
        uw = (tw - 1.0) / atlas_size
        vh = (th - 1.0) / atlas_size

        manifest_entries[it["slotId"]] = {
            "atlasIndex": atlas_idx,
            "uvRect": [round(uw, 6), round(vh, 6), round(u0, 6), round(v0, 6)],
            "pxRect": [x, y, tw, th],
            "texDiv": it["texDiv"],
            "blendMode": it["blendMode"],
            "isFullColor": True,
            "synthesizedAlpha": it["synthesizedAlpha"],
            "riotPath": it["riotPath"],
        }
        x += tw + pad
        row_h = max(row_h, th)

    atlases.append(cur_atlas)
    if len(atlases) > 1:
        raise RuntimeError(f"STRICT 1-ATLAS BUDGET EXCEEDED: got {len(atlases)} atlases (must fit 100% into 1x 2048x2048!)")

    RES_VFX_DIR.mkdir(parents=True, exist_ok=True)
    saved = []
    # Remove stale _b if we fit in 1 atlas
    old_b = RES_VFX_DIR / "riot_vfx_atlas_b.bytes"
    if len(atlases) == 1 and old_b.exists():
        old_b.unlink()
    for idx, img in enumerate(atlases):
        suffix = "a" if idx == 0 else "b"
        out_path = RES_VFX_DIR / f"riot_vfx_atlas_{suffix}.bytes"
        img.save(out_path, format="PNG", optimize=True)
        img.save(RAW_VFX_DIR / f"atlas_preview_{suffix}.png", format="PNG")
        saved.append(out_path)
        print(f"  [ATLAS] {out_path.name}: {img.size[0]}x{img.size[1]}, {out_path.stat().st_size // 1024} KB")

    # Add zero-pixel JSON aliases for legacy RiotVfxAtlas.cs presets (Summoners, Turrets, Minions)
    legacy_aliases = {
        "summoner_heal": "leesin_w2_ring",
        "summoner_ignite": "shared_firealpha",
        "summoner_recall": "yasuo_q3_indicator_ring",
        "turret_shot": "shared_hit_spark_blue",
        "turret_impact": "shared_flare_sun",
        "minion_ranged_bolt": "shared_hit_spark_blue",
        "minion_siege_shot": "shared_firealpha",
        "shared_spark": "leesin_e1_sparks",
        "yasuo_q3_tornado_swirl": "yasuo_q3_blast",
        "yasuo_w_wall_veil": "yasuo_w_wall_main",
        "yasuo_w_wall_veil_2": "yasuo_w_wall_main2",
        "yasuo_w_wall_base": "yasuo_w_indicator",
        "yasuo_w_wall_ground": "yasuo_w_ground_crack",
        "yasuo_eq_ring": "yasuo_eq_inner_wind",
        "yasuo_r_slash": "yasuo_r_wind_blast",
        "yasuo_q3_dust": "yasuo_q3_smoke",
        "leesin_q1_trail": "leesin_q1_trail_soft",
        "leesin_q2_dash": "leesin_q1_smoke_trail",
        "leesin_w1_shield": "leesin_w1_shield_rim",
        "leesin_e1_dragon_glow": "leesin_e1_dragon_hi",
        "leesin_e1_shockring": "leesin_e1_flash_ring",
        "leesin_r_impact": "leesin_r_impact_flash",
        "leesin_r_bolts": "leesin_r_hit_bolts",
        "leesin_aa_hit": "leesin_r_flare",
        "zed_w_shadow_smoke": "zed_shadow_wisps",
        "zed_w_foot_ring": "zed_w_groundproj",
        "zed_r_mark_x": "zed_r_mark_alpha",
        "zed_r_detonation": "zed_r_blast_nova",
    }
    for alias, target in legacy_aliases.items():
        if alias not in manifest_entries and target in manifest_entries:
            manifest_entries[alias] = dict(manifest_entries[target])

    noise_e = manifest_entries["__noise_dual_fbm"]
    manifest = {
        "version": 3,
        "atlasCount": len(atlases),
        "atlasSize": atlas_size,
        "paddingPx": pad,
        "noiseUvRect": noise_e["uvRect"],
        "noiseAtlasIndex": noise_e["atlasIndex"],
        "entries": manifest_entries,
    }
    (RES_VFX_DIR / "riot_vfx_manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    return manifest, saved


def pack_all_meshes(mesh_map: dict[str, str]) -> list[dict]:
    COMPILED_MESH_DIR.mkdir(parents=True, exist_ok=True)
    packed = []
    for mesh_id, (wad_group, bname, orient_mode) in AUTHENTIC_MESHES.items():
        full_path = mesh_map.get(bname.lower())
        if not full_path:
            raise RuntimeError(f"Mesh {bname} not found in Riot bin files!")
        raw = fra.read_from_local_wads(full_path, WAD_GROUPS[wad_group])
        if not raw:
            raise RuntimeError(f"Mesh {full_path} not found in local WADs!")
        parsed = ira.parse_scb_mesh(raw)
        if parsed is None:
            raise RuntimeError(f"Failed to parse SCB mesh {full_path}")
        verts, uvs, tris = parsed
        verts_norm, raw_meters = normalize_authentic_mesh(verts, orient_mode)
        (COMPILED_MESH_DIR / f"{mesh_id}.scb").write_bytes(raw)
        packed.append({
            "meshId": mesh_id,
            "riotPath": full_path,
            "orientMode": orient_mode,
            "rawMeters": raw_meters,
            "verts": verts_norm,
            "uvs": uvs,
            "tris": tris,
        })
        print(f"  [MESH] {mesh_id:24s} <- {os.path.basename(full_path):34s} | tris={len(tris):4d} | rawM={raw_meters} | mode={orient_mode}")

    # Binary format RVM1 (exact format read by RiotVfxAtlas.EnsureRiotMeshesLoaded: magic RVM1 + count + interleaved x,y,z,u,v + u16 tris)
    buf = io.BytesIO()
    buf.write(b"RVM1")
    buf.write(struct.pack("<I", len(packed)))
    meta_out = []
    for item in packed:
        name_b = item["meshId"].encode("utf-8")
        v = item["verts"].astype("<f4")
        uv = item["uvs"].astype("<f4")
        tr = item["tris"].reshape(-1).astype("<u2")
        interleaved = np.concatenate([v, uv], axis=1).astype("<f4")
        buf.write(struct.pack("<H", len(name_b)))
        buf.write(name_b)
        buf.write(struct.pack("<II", len(v), len(tr)))
        buf.write(interleaved.tobytes())
        buf.write(tr.tobytes())
        meta_out.append({
            "meshId": item["meshId"],
            "riotPath": item["riotPath"],
            "orientMode": item["orientMode"],
            "rawMeters": item["rawMeters"],
            "vertices": int(len(v)),
            "triangles": int(len(tr) // 3),
        })

    out_path = RES_VFX_DIR / "riot_vfx_meshes.bytes"
    out_path.write_bytes(buf.getvalue())
    print(f"  [MESH-PACK] {out_path.name}: {len(packed)} authentic Riot .scb meshes, {out_path.stat().st_size // 1024} KB")
    return meta_out


def write_emitter_mapping_doc(systems: list[dict], mesh_meta: list[dict], manifest: dict, atlas_paths: list[Path]):
    REVIEW_DIR.mkdir(parents=True, exist_ok=True)
    lines = [
        "# ÁNH XẠ DATA-DRIVEN RIOT VFX SYSTEMS & MULTI-EMITTER — STEP-06C.4",
        "",
        "## 1. Tổng hợp tài nguyên biên dịch từ `skin0.bin.json` & WAD gốc Riot",
        f"- **Số hệ thống VFX Multi-Emitter đã biên dịch**: **`{len(systems)}`** hệ thống (Yasuo, Lee Sin ASU, Zed) lưu tại `client/MobaClient/Assets/Resources/VFX/riot_vfx_systems.json`.",
        f"- **Số texture VFX gốc Riot trong Atlas**: **`{len(manifest['entries']) - 1}`** textures (`+ 1` dual fBM noise) đóng gói gọn trong **`{manifest['atlasCount']}`** tấm Atlas `2048x2048` ("
        + ", ".join(f"`{p.name}` ({p.stat().st_size // 1024} KB)" for p in atlas_paths)
        + ").",
        f"- **Số Mesh 3D `.scb` gốc Riot**: **`{len(mesh_meta)}`** meshes (100% đúng file gốc từ `skin0.bin.json`, **XÓA hoàn toàn** lỗi gán nhầm `yasuo_base_e_q_blade_trail.scb` vào Windwall và **XÓA hoàn toàn** `Xerath_DI_Blastring.scb`).",
        "",
        f"## 2. Danh sách {len(mesh_meta)} Mesh 3D `.scb` gốc Riot (100% ánh xạ chính xác)",
        "",
        "| Mesh ID | Đường dẫn `.scb` gốc Riot | Tam giác | Kích thước gốc (m) | Chế độ chuẩn hóa |",
        "| :--- | :--- | :---: | :---: | :--- |",
    ]
    for m in mesh_meta:
        lines.append(f"| `{m['meshId']}` | `{m['riotPath']}` | `{m['triangles']}` | `{m['rawMeters']}` | `{m['orientMode']}` |")

    lines.extend(["", "## 3. Chi tiết từng Hệ thống VFX & Danh sách Multi-Emitter (`riot_vfx_systems.json`)", ""])
    for s in systems:
        src = s["source"]
        lines.append(f"### `{s['id']}` — {s['champion']} `{s['skill']}`")
        lines.append(
            f"- **Nguồn `skin0.bin.json`**: `{src['riotSystem']}` (xác minh trong bin: `{src['verifiedInBin']}`, tổng emitter gốc: `{src['totalBinEmitters']}`, emitter cốt lõi biên dịch: `{len(s['emitters'])}`)."
        )
        lines.append(f"- **Ánh xạ từ các emitter gốc**: `{', '.join(src['mappedFromBinEmitters'])}`")
        lines.append("")
        lines.append("| Emitter | Loại (`kind`) | Hướng (`orientation`) | Texture Slot (Riot `.tex`) | Mesh `.scb` | Flipbook | BlendMode | Màu sắc chính (RGBA) |")
        lines.append("| :--- | :--- | :--- | :--- | :--- | :---: | :---: | :--- |")
        for em in s["emitters"]:
            tex_slot = em.get("textureSlot", "")
            tex_riot = os.path.basename(manifest["entries"].get(tex_slot, {}).get("riotPath", ""))
            mesh_id = em.get("meshId", "") or "—"
            td = em.get("texDiv", [1, 1])
            ck = em.get("colorKeys", [])
            col_s = f"({ck[0]['r']},{ck[0]['g']},{ck[0]['b']},{ck[0]['a']})" if ck else "—"
            if len(ck) > 1:
                col_s += f" -> ({ck[-1]['r']},{ck[-1]['g']},{ck[-1]['b']},{ck[-1]['a']})"
            lines.append(
                f"| `{em['name']}` | `{em['kind']}` | `{em['orientation']}` | `{tex_slot}` (`{tex_riot}`) | `{mesh_id}` | `{td[0]}x{td[1]}` | `{em['blendMode']}` | `{col_s}` |"
            )
        lines.append("")

    out_md = REVIEW_DIR / "emitter_mapping.md"
    out_md.write_text("\n".join(lines), encoding="utf-8")
    print(f"  [DOC] Wrote {out_md}")


def write_raw_bin_extract_summary(raw_systems: dict[str, dict], compiled_systems: list[dict]):
    """STEP-06D mandatory deliverable: dump verbatim parameters parsed from Riot skin0.bin / __linked / map11.bin."""
    out_dir = REPO_ROOT / "artifacts" / "review" / "STEP-06D-FULL-PARITY"
    out_dir.mkdir(parents=True, exist_ok=True)

    def dump_val(v):
        if v is None:
            return None
        if isinstance(v, (int, float, bool, str)):
            return v
        if isinstance(v, (list, tuple)):
            return [dump_val(x) for x in v[:12]]
        if isinstance(v, dict):
            if "constantValue" in v:
                return dump_val(v["constantValue"])
            if "dynamics" in v and isinstance(v["dynamics"], dict):
                dyn = v["dynamics"]
                return {
                    "times": dump_val(dyn.get("times")),
                    "values": dump_val(dyn.get("values")),
                }
            return {k: dump_val(val) for k, val in list(v.items())[:8]}
        return str(v)

    summary_systems = []
    for cs in compiled_systems:
        rname = cs.get("source", {}).get("riotSystem", "")
        raw_sys = raw_systems.get(rname.lower())
        raw_emitters_dump = []
        if isinstance(raw_sys, dict):
            all_ems = (raw_sys.get("complexEmitterDefinitionData") or []) + (raw_sys.get("simpleEmitterDefinitionData") or [])
            for em in all_ems:
                if not isinstance(em, dict):
                    continue
                ef = extract_emitter_fields(em)
                # Extract raw Riot bin fields verbatim
                uv_scroll = em.get("uvScrollRate") or em.get("uvScrollRateMult")
                color_raw = em.get("color") or em.get("birthColor") or em.get("colorOverLife")
                scale_raw = em.get("birthScale0") or em.get("scale0") or em.get("particleSize")
                rate_raw = em.get("rate")
                burst_raw = em.get("burstCount") or em.get("isSingleParticle")
                vel_raw = em.get("birthVelocity") or em.get("velocity")
                orient_raw = em.get("particleIsLocalOrientation") or em.get("isLocalOrientation") or em.get("rendermode") or em.get("renderMode")
                bind_raw = em.get("bindWeight") or em.get("attachToBone") or em.get("boneName")
                erosion_raw = em.get("alphaRef") or em.get("erosion") or em.get("pass")
                raw_emitters_dump.append({
                    "emitterName": em.get("emitterName") or ef.get("name") or "",
                    "texture": ef.get("texture") or "",
                    "mesh": ef.get("mesh") or "",
                    "primitiveType": ef.get("primitiveType") or "",
                    "texDiv": ef.get("texDiv"),
                    "uvScroll": dump_val(uv_scroll),
                    "blendMode": ef.get("blendMode"),
                    "rawBlendModeId": em.get("blendMode"),
                    "color": dump_val(color_raw),
                    "scale": dump_val(scale_raw),
                    "rate": dump_val(rate_raw),
                    "burstCount": dump_val(burst_raw),
                    "lifetime": ef.get("lifetime"),
                    "velocity": dump_val(vel_raw),
                    "orientation": dump_val(orient_raw),
                    "bindBone": dump_val(bind_raw),
                    "erosion": dump_val(erosion_raw),
                })

        summary_systems.append({
            "compiledSystemId": cs["id"],
            "champion": cs["champion"],
            "skill": cs["skill"],
            "riotSystemName": rname,
            "verifiedInBin": bool(raw_sys is not None),
            "sourceBinTag": raw_sys.get("_sourceTag") if isinstance(raw_sys, dict) else "NOT_FOUND",
            "rawEmitterCount": len(raw_emitters_dump),
            "compiledEmitterCount": len(cs.get("emitters", [])),
            "rawBinEmitters": raw_emitters_dump,
        })

    payload = {
        "step": "STEP-06D-FULL-PARITY",
        "totalLoadedBinSystems": len(raw_systems),
        "compiledSystemsCount": len(summary_systems),
        "systems": summary_systems,
    }
    out_json = out_dir / "raw_bin_extract_summary.json"
    out_json.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    print(f"  [RAW-BIN] Wrote {out_json} ({len(summary_systems)} systems, {out_json.stat().st_size // 1024} KB)")


def main():
    print("=== [STEP-06C.4] Compiling Data-Driven Riot VFX Systems from skin0.bin.json + Local WADs ===")
    raw_systems = load_all_riot_vfx_systems()
    print(f"Loaded {len(raw_systems)} real VfxSystemDefinitionData from Riot bin/WAD files.")
    tex_map, mesh_map = find_riot_asset_maps(raw_systems)
    print(f"Indexed {len(tex_map)} authentic texture paths & {len(mesh_map)} authentic .scb mesh paths.")

    # 1. Extract & clean all textures
    COMPILED_TEX_DIR.mkdir(parents=True, exist_ok=True)
    tex_records = []
    missing_tex = []
    for slot_id, (wad_group, name_or_path, tex_div, blend_mode, preserve_dark) in AUTHENTIC_TEXTURES.items():
        im, riot_path = fetch_texture_image(slot_id, wad_group, name_or_path, tex_map)
        if im is None:
            missing_tex.append((slot_id, name_or_path))
            continue
        cleaned, synth_a = clean_alpha_smart(im, blend_mode, preserve_dark)
        tw, th = choose_tile_size(cleaned.width, cleaned.height, tex_div)
        cleaned.save(COMPILED_TEX_DIR / f"{slot_id}.png", format="PNG")
        tex_records.append({
            "slotId": slot_id,
            "image": cleaned,
            "w": tw,
            "h": th,
            "texDiv": tex_div,
            "blendMode": blend_mode,
            "synthesizedAlpha": synth_a,
            "riotPath": riot_path,
        })

    if missing_tex:
        print(f"  [WARN] Missing textures ({len(missing_tex)}): {missing_tex}")
        raise RuntimeError(f"Missing required authentic Riot textures: {missing_tex}")

    print(f"Extracted {len(tex_records)} authentic Riot VFX textures (0 missing).")

    # 2. Pack <= 2 2048x2048 Atlases
    manifest, atlas_paths = pack_all_atlases(tex_records)

    # 3. Extract & pack 15 authentic .scb meshes
    mesh_meta = pack_all_meshes(mesh_map)

    # 4. Compile data-driven multi-emitter systems JSON
    compiled_systems = build_compiled_vfx_systems(raw_systems)
    # Validate every textureSlot & meshId referenced by emitters exists!
    valid_meshes = {m["meshId"] for m in mesh_meta} | {"zed_e_ring360"}
    for s in compiled_systems:
        for em in s["emitters"]:
            ts = em["textureSlot"]
            if ts not in manifest["entries"]:
                raise RuntimeError(f"System {s['id']} emitter {em['name']} references missing textureSlot {ts}")
            mid = em.get("meshId")
            if mid and mid not in valid_meshes:
                raise RuntimeError(f"System {s['id']} emitter {em['name']} references missing meshId {mid}")

    out_sys = RES_VFX_DIR / "riot_vfx_systems.json"
    out_sys.write_text(
        json.dumps({"version": 1, "systems": compiled_systems}, indent=2),
        encoding="utf-8",
    )
    print(f"  [SYSTEMS] Wrote {out_sys.name}: {len(compiled_systems)} systems, {out_sys.stat().st_size // 1024} KB")

    # 5. Write emitter_mapping.md & STEP-06D raw_bin_extract_summary.json
    write_emitter_mapping_doc(compiled_systems, mesh_meta, manifest, atlas_paths)
    write_raw_bin_extract_summary(raw_systems, compiled_systems)
    print("=== COMPILE COMPLETE ===")


if __name__ == "__main__":
    main()
