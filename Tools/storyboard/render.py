"""Render a scene's storyboard stills.

    pip install bpy pillow          (Blender as a Python module; no Unity, no GPU)
    python Tools/storyboard/render.py raid OUT_DIR [--quick] [shot ...]

--quick = small and grainy, for checking framing. Shot ids limit the run to those shots. Shots render in parallel.
"""
import importlib.util, json, os, subprocess, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    a = sys.argv[1:]
    quick, one = '--quick' in a, '--one' in a
    a = [x for x in a if not x.startswith('--')]
    scene, out, only = a[0], os.path.abspath(a[1]), a[2:]
    folder = os.path.join(HERE, 'scenes', scene)
    os.makedirs(out, exist_ok=True)
    if not one:
        ids = [s['id'] for s in json.load(open(os.path.join(folder, 'scene.json'), encoding='utf-8'))['shots']]
        bad = set(only) - set(ids)
        if bad: sys.exit('no such shot: ' + ', '.join(sorted(bad)))
        todo, running, failed = [i for i in ids if not only or i in only], [], []
        while todo or running:
            while todo and len(running) < 2:
                i = todo.pop(0)
                running.append((i, time.time(), subprocess.Popen([sys.executable, __file__, scene, out, i, '--one'] + (['--quick'] if quick else []),
                                                                stdout=subprocess.DEVNULL, stderr=subprocess.PIPE, text=True)))
            time.sleep(0.3)
            for r in [r for r in running if r[2].poll() is not None]:
                running.remove(r); err = r[2].stderr.read()
                ok = r[2].returncode == 0 and os.path.exists(os.path.join(out, r[0] + '.jpg'))
                print('%s %s %.0fs' % (r[0], 'ok' if ok else 'FAILED\n' + err[-1500:], time.time() - r[1]), flush=True)
                if not ok: failed.append(r[0])
        sys.exit(1 if failed else 0)
    sys.path.insert(0, HERE)
    spec = importlib.util.spec_from_file_location('stage', os.path.join(folder, 'stage.py'))
    stage = importlib.util.module_from_spec(spec); spec.loader.exec_module(stage)
    stage.render(only[0], os.path.join(out, only[0] + '.jpg'), dict(width=640, height=272, samples=10) if quick else dict(width=1280, height=544, samples=24))


main()
