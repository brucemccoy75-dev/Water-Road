"""Build a scene's review page: the stills played at their real timing with the subtitles, then the shot list.

    python Tools/storyboard/build_page.py raid STILLS_DIR SITE_DIR

Writes SITE_DIR/index.html beside a copy of each still. Everything on the page comes from scenes/<scene>/scene.json.
"""
import html, json, os, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
MOVES = {'in', 'out', 'left', 'right', 'up', 'still'}


def main():
    scene, stills, site = sys.argv[1:4]
    s = json.load(open(os.path.join(HERE, 'scenes', scene, 'scene.json'), encoding='utf-8'))
    e = html.escape
    os.makedirs(site, exist_ok=True)
    t, rows, data = 0.0, [], []
    secs = lambda v: ('%.1f' % v).rstrip('0').rstrip('.')
    for n, sh in enumerate(s['shots'], 1):
        if sh['move'] not in MOVES: sys.exit('%s: unknown move %r' % (sh['id'], sh['move']))
        src = os.path.join(stills, sh['id'] + '.jpg')
        if not os.path.exists(src): sys.exit('missing still: ' + src)
        shutil.copyfile(src, os.path.join(site, sh['id'] + '.jpg'))
        line = sh.get('line')
        data.append(dict(id=sh['id'], title=sh['title'], at=t, len=sh['seconds'], move=sh['move'], who=line and line['who'], text=line and line['text'], sound=sh['sound']))
        rows.append('<li id="shot-%d"><button class="still" data-go="%d" aria-label="Play from shot %d"><img src="%s.jpg" alt="%s" loading="lazy" width="1280" height="544"></button><div><h3>%d. %s%s</h3><p class="t">%s to %s s</p><p>%s</p>%s<dl><dt>Camera</dt><dd>%s</dd><dt>Sound</dt><dd>%s</dd></dl>%s</div></li>' % (
            n, n - 1, n, sh['id'], e(sh['what']), n, e(sh['title']), ' <b>New</b>' if sh['source'] == 'new' else '', secs(t), secs(t + sh['seconds']), e(sh['what']),
            '<blockquote><cite>%s</cite> %s</blockquote>' % (e(line['who']), e(line['text'])) if line else '', e(sh['camera']), e(sh['sound']),
            '<p class="n">%s</p>' % e(sh['note']) if sh.get('note') else ''))
        t += sh['seconds']
    page = open(os.path.join(HERE, 'page.html'), encoding='utf-8').read()
    fill = {'TITLE': e(s['title']), 'BEAT': e(s['beat']), 'SUMMARY': e(s['summary']), 'PLAYS': e(s['plays']), 'LIGHT': e(s['light']), 'TOTAL': secs(t),
            'COUNT': str(len(data)), 'ROWS': '\n'.join(rows), 'DATA': json.dumps(data, ensure_ascii=False).replace('<', '\\u003c')}
    for k, v in fill.items(): page = page.replace('{{%s}}' % k, v)
    open(os.path.join(site, 'index.html'), 'w', encoding='utf-8').write(page)
    print('%d shots, %s s -> %s' % (len(data), secs(t), site))


main()
