"""
Water Road icon generator: drives a local ComfyUI (http://127.0.0.1:8188 by default) to paint every
item and skill icon, and every talker's face, in manifest.json with one locked style prompt, then finishes them as 256 px PNGs in
Assets/WaterRoad/Resources/Icons/{Items,Skills,Faces}/<id>.png (faces 320 px), which the HUD loads by id.

  python Tools/icons/gen_icons.py generate [--only id,id] [--variants 3] [--ckpt NAME] [--force]
  python Tools/icons/gen_icons.py sheet            # IconsRaw/sheet-*.png, numbered variants
  python Tools/icons/gen_icons.py finish           # picks.json (id -> variant, default 0) -> Resources

The shipped set (2026-12-13) was painted with Juggernaut-XL_v9_RunDiffusionPhoto_v2.safetensors
(RunDiffusion, https://huggingface.co/RunDiffusion/Juggernaut-XL-v9, licence CreativeML Open RAIL-M,
which lets the images be used commercially) at 1024 px, 30 steps, cfg 5.5, dpmpp_2m karras; picks.json says which
variant of each was kept. Seeds come from the id, so the same model and prompts repaint the same pictures.

Needs only the standard library and Pillow (ComfyUI's own python has both). Raw paintings stay in
IconsRaw/ (git-ignored) so a re-run only paints what is missing.
"""
import argparse, hashlib, json, os, sys, time, urllib.parse, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
RAW = os.path.join(ROOT, "IconsRaw")      # not Temp/: Unity empties Temp/ whenever the editor closes
OUT = os.path.join(ROOT, "Assets", "WaterRoad", "Resources", "Icons")
MANIFEST = json.load(open(os.path.join(HERE, "manifest.json"), encoding="utf-8"))
PICKS = os.path.join(HERE, "picks.json")


def http(server, path, data=None):
    req = urllib.request.Request(server + path, data=json.dumps(data).encode() if data is not None else None,
                                 headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=600) as r:
        return r.read()


def pick_ckpt(server, wanted):
    info = json.loads(http(server, "/object_info/CheckpointLoaderSimple"))
    names = info["CheckpointLoaderSimple"]["input"]["required"]["ckpt_name"][0]
    if wanted:
        hit = [n for n in names if wanted.lower() in n.lower()]
        if not hit: sys.exit(f"no checkpoint matches {wanted!r}; have: {names}")
        return hit[0]
    for key in ("juggernaut", "dreamshaper", "sdxl", "xl", "flux"):
        hit = [n for n in names if key in n.lower() and "refiner" not in n.lower() and "inpaint" not in n.lower()]
        if hit: return hit[0]
    if not names: sys.exit("ComfyUI has no checkpoints")
    return names[0]


def jobs():
    st = MANIFEST["style"]
    for kind, table, pos, neg in (("Items", MANIFEST["items"], st["positive"], st["negative"]),
                                  ("Skills", MANIFEST["skills"], st["skillPositive"], st["skillNegative"]),
                                  ("Faces", MANIFEST.get("faces", {}), st.get("facePositive", ""), st.get("faceNegative", ""))):
        for id_, (subject, light) in table.items():
            yield kind, id_, pos.format(subject=subject, light=st["light"][light]), neg


def seed_of(id_, v):
    return int(hashlib.sha1(f"{id_}:{v}".encode()).hexdigest()[:8], 16)


def graph(ckpt, pos, neg, seed, size, steps, cfg):
    flux = "flux" in ckpt.lower()
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": ckpt}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"text": pos, "clip": ["1", 1]}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"text": "" if flux else neg, "clip": ["1", 1]}},
        "4": {"class_type": "EmptyLatentImage", "inputs": {"width": size, "height": size, "batch_size": 1}},
        "5": {"class_type": "KSampler", "inputs": {
            "model": ["1", 0], "positive": ["2", 0], "negative": ["3", 0], "latent_image": ["4", 0], "seed": seed,
            "steps": 20 if flux else steps, "cfg": 1.0 if flux else cfg,
            "sampler_name": "euler" if flux else "dpmpp_2m", "scheduler": "simple" if flux else "karras", "denoise": 1.0}},
        "6": {"class_type": "VAEDecode", "inputs": {"samples": ["5", 0], "vae": ["1", 2]}},
        "7": {"class_type": "SaveImage", "inputs": {"images": ["6", 0], "filename_prefix": "waterroad_icon"}},
    }


def run(server, g):
    pid = json.loads(http(server, "/prompt", {"prompt": g}))["prompt_id"]
    while True:
        time.sleep(1.0)
        h = json.loads(http(server, f"/history/{pid}"))
        if pid in h:
            if h[pid].get("status", {}).get("status_str") == "error": raise RuntimeError(json.dumps(h[pid]["status"])[:800])
            for node in h[pid]["outputs"].values():
                for im in node.get("images", []):
                    q = urllib.parse.urlencode({"filename": im["filename"], "subfolder": im["subfolder"], "type": im["type"]})
                    return http(server, "/view?" + q)


def generate(a):
    ckpt = pick_ckpt(a.server, a.ckpt)
    size = a.size or (512 if "1.5" in ckpt or "sd15" in ckpt.lower() else 1024)
    print(f"checkpoint {ckpt}, {size}px")
    only = set(a.only.split(",")) if a.only else None
    for kind, id_, pos, neg in jobs():
        if only and id_ not in only: continue
        for v in range(a.variants):
            path = os.path.join(RAW, kind, f"{id_}_{v}.png")
            if os.path.exists(path) and not a.force: continue
            os.makedirs(os.path.dirname(path), exist_ok=True)
            t = time.time()
            png = run(a.server, graph(ckpt, pos, neg, seed_of(id_, v), size, a.steps, a.cfg))
            open(path, "wb").write(png)
            print(f"{kind}/{id_}_{v} {time.time() - t:.0f}s", flush=True)
    try: http(a.server, "/free", {"unload_models": True, "free_memory": True})   # hand the memory back for Unity
    except Exception as e: print("free:", e)


def sheet(a):
    from PIL import Image, ImageDraw
    for kind in ("Items", "Skills", "Faces"):
        ids = list(MANIFEST.get(kind.lower(), {}).keys())
        cell, per = 160, 16
        for page in range(0, len(ids), per):
            chunk = ids[page:page + per]
            im = Image.new("RGB", (cell * a.variants + 220, cell * len(chunk)), (20, 18, 16))
            d = ImageDraw.Draw(im)
            for r, id_ in enumerate(chunk):
                d.text((6, r * cell + 70), id_, fill=(240, 230, 210))
                for v in range(a.variants):
                    p = os.path.join(RAW, kind, f"{id_}_{v}.png")
                    if os.path.exists(p): im.paste(Image.open(p).convert("RGB").resize((cell - 6, cell - 6)), (220 + v * cell, r * cell + 3))
                    d.text((222 + v * cell, r * cell + 4), str(v), fill=(255, 210, 122))
            out = os.path.join(RAW, f"sheet-{kind.lower()}-{page // per + 1}.png")
            im.save(out); print(out)


def finish(a):
    from PIL import Image, ImageChops, ImageDraw, ImageFilter
    picks = json.load(open(PICKS)) if os.path.exists(PICKS) else {}
    n = 0
    only = set(a.only.split(",")) if a.only else None
    for kind, id_, _, _ in jobs():
        if only and id_ not in only: continue
        src = os.path.join(RAW, kind, f"{id_}_{picks.get(id_, 0)}.png")
        if not os.path.exists(src): print("missing", src); continue
        px = 320 if kind == "Faces" else 256      # faces fill the talk window's 230 px frame at 1.4x UI scale
        im = Image.open(src).convert("RGB").resize((px, px), Image.LANCZOS)
        im = im.filter(ImageFilter.UnsharpMask(radius=1.2, percent=60, threshold=2))
        # One shared vignette so every icon sits on the same dark ground.
        k = px / 256
        mask = Image.new("L", (px, px), 0)
        ImageDraw.Draw(mask).ellipse((-40 * k, -40 * k, 296 * k, 296 * k), fill=255)
        mask = mask.filter(ImageFilter.GaussianBlur(28 * k))
        dark = Image.new("RGB", (px, px), (14, 12, 11))
        im = Image.composite(im, dark, mask)
        dst = os.path.join(OUT, kind, f"{id_}.png")
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        im.save(dst, optimize=True); n += 1
    print(f"{n} icons -> {OUT}")


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("cmd", choices=["generate", "sheet", "finish"])
    p.add_argument("--server", default="http://127.0.0.1:8188")
    p.add_argument("--ckpt"); p.add_argument("--only"); p.add_argument("--force", action="store_true")
    p.add_argument("--variants", type=int, default=3); p.add_argument("--size", type=int)
    p.add_argument("--steps", type=int, default=30); p.add_argument("--cfg", type=float, default=5.5)
    a = p.parse_args()
    {"generate": generate, "sheet": sheet, "finish": finish}[a.cmd](a)
