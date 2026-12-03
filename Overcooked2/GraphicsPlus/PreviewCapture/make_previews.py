"""Makes the Graphics Plus preview pictures from the screenshots capture.ps1 took.

    python make_previews.py <shots folder> [<Previews folder>]

For each row of crops.tsv (key, screenshots, zoom, centre): takes <screenshots>.<i>.png for every
value i, finds where they differ most (or uses the centre given as x,y fractions of the screen),
crops every value to the same window, zoomed in that many times, and saves Previews/<key>.<i>.jpg.
Writes Previews/zoom.tsv (key, zoom) for the panel. Old pictures in Previews are removed first.
"""
import os
import sys
import glob
from PIL import Image, ImageChops, ImageFilter

OUT_W, OUT_H = 854, 480
QUALITY = 80
GRID_W, GRID_H = 320, 180  # where the differences are measured
NOISE = 10  # smallest change of a pixel (0-255) that counts

here = os.path.dirname(os.path.abspath(__file__))


def frames(shots, name):
    found = []
    i = 0
    while True:
        path = os.path.join(shots, '%s.%d.png' % (name, i))
        if not os.path.exists(path):
            break
        found.append(Image.open(path).convert('RGB'))
        i += 1
    return found


def difference_map(images):
    """How much each spot changes from one value to the next, on a GRID_W x GRID_H grid. Only
    clear changes count (a pixel at least NOISE apart), so a thin effect (heat haze ripples,
    highlights, jagged edges) wins over faint changes spread everywhere."""
    total = [0] * (GRID_W * GRID_H)
    for a, b in zip(images, images[1:]):
        d = ImageChops.difference(a, b).convert('L').point(lambda v: v if v >= NOISE else 0)
        for n, v in enumerate(d.resize((GRID_W, GRID_H), Image.BOX).getdata()):
            total[n] += v
    return total


def best_window(total, ww, wh, centre_bias=0.15):
    """Top-left of the ww x wh window (grid cells) with the most change, a little in favour of the middle."""
    W, H = GRID_W, GRID_H
    integral = [[0] * (W + 1) for _ in range(H + 1)]
    for y in range(H):
        row = 0
        for x in range(W):
            row += total[y * W + x]
            integral[y + 1][x + 1] = integral[y][x + 1] + row
    best, at = -1.0, (0, 0)
    peak = None
    step = 2
    for y in range(0, H - wh + 1, step):
        for x in range(0, W - ww + 1, step):
            s = integral[y + wh][x + ww] - integral[y][x + ww] - integral[y + wh][x] + integral[y][x]
            if peak is None or s > peak:
                peak = s
    for y in range(0, H - wh + 1, step):
        for x in range(0, W - ww + 1, step):
            s = integral[y + wh][x + ww] - integral[y][x + ww] - integral[y + wh][x] + integral[y][x]
            cx, cy = (x + ww / 2) / W - 0.5, (y + wh / 2) / H - 0.5
            score = s - centre_bias * peak * (cx * cx + cy * cy) * 2
            if score > best:
                best, at = score, (x, y)
    return at


def main():
    shots = sys.argv[1]
    previews = sys.argv[2] if len(sys.argv) > 2 else os.path.join(here, '..', 'Previews')
    rows = []
    with open(os.path.join(here, 'crops.tsv'), encoding='utf-8') as f:
        for line in f:
            line = line.rstrip('\n')
            if not line.strip() or line.startswith('#'):
                continue
            cells = line.split('\t')
            rows.append((cells[0], cells[1], float(cells[2]), cells[3] if len(cells) > 3 else 'auto'))

    os.makedirs(previews, exist_ok=True)
    for old in glob.glob(os.path.join(previews, '*.jpg')) + glob.glob(os.path.join(previews, '*.tsv')):
        os.remove(old)

    zooms = []
    total_bytes = 0
    for key, name, zoom, centre in rows:
        images = frames(shots, name)
        if len(images) < 2:
            print('MISSING', key, name, len(images))
            continue
        W, H = images[0].size
        cw, ch = round(W / zoom), round(H / zoom)
        if centre == 'auto':
            if zoom <= 1.0:
                left, top = 0, 0
            else:
                gx, gy = best_window(difference_map(images), round(GRID_W / zoom), round(GRID_H / zoom))
                left, top = round(gx * W / GRID_W), round(gy * H / GRID_H)
        else:
            fx, fy = (float(v) for v in centre.split(','))
            left, top = round(fx * W - cw / 2), round(fy * H - ch / 2)
        left = max(0, min(W - cw, left))
        top = max(0, min(H - ch, top))
        box = (left, top, left + cw, top + ch)
        for i, im in enumerate(images):
            out = im.crop(box).resize((OUT_W, OUT_H), Image.LANCZOS)
            path = os.path.join(previews, '%s.%d.jpg' % (key, i))
            out.save(path, quality=QUALITY, optimize=True, progressive=False)
            total_bytes += os.path.getsize(path)
        zooms.append('%s\t%g' % (key, zoom))
        print('%-22s %-24s %d values, zoom %g, centre %.2f,%.2f' % (
            key, name, len(images), zoom, (left + cw / 2) / W, (top + ch / 2) / H))
    with open(os.path.join(previews, 'zoom.tsv'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(zooms) + '\n')
    print('total %.1f MB' % (total_bytes / 1048576.0))


if __name__ == '__main__':
    main()
