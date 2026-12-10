#!/usr/bin/env python3
"""Builds the Wheelhouse vector masters: wheelhouse-symbol.svg, wheelhouse-lockup.svg and favicon.svg.

Both the boat and the lettering are constructed, not traced. The boat is four filleted polygons cut by two gaps of
one width on two shared angles, mirrored about one axis. The lettering is drawn from straight stems and
superelliptic quadrants on one baseline, x-height and stem width; the s is half a contour turned 180 degrees about
its centre. The positions were measured once from the approved Soft folds raster
(`product/brand/soft-folds/wheelhouse-wordmark.png`, 1,173 x 163), so every master shares its pixel frame: the
symbol's 308 x 163 frame is the lockup's left part, and the lettering starts at x 308.
Usage: python3 build-wheelhouse-svg.py <out-dir>
"""
import math
import os
import sys

INK, FOLD = '#0A0B09', '#8A8A89'          # light-surface ink and the gray lower fold, kept in every variant
INK_DARK = '#FFFFFF'                     # dark-surface ink


def num(v):
    s = ('%.1f' % v).rstrip('0').rstrip('.')
    return '0' if s == '-0' else s


def pt(p):
    return f'{num(p[0])} {num(p[1])}'


# --- Boat --------------------------------------------------------------------------------------------------------
X0 = 155.0             # mirror axis
GAP = 12.0             # perpendicular width of both fold gaps
FOLD, HULL = 25.0, 32.5  # gap angles from horizontal: under the top diamond; under the wings
TOP, SIDE = 46.5, 64.2   # the diamond's upper edges; the wings' outer edges
FOLD_Y = 99.5          # where the wings' upper edges, extended, cross the axis
APEX_Y = 100.9         # the gray fold's apex (sharp)
TOP_Y = 5.8            # the diamond's apex (sharp)
WING_Y = 146.9         # the wings' lowest corner (sharp)
BASE_Y = 154.5         # the gray fold's base


def tan(a):
    return math.tan(math.radians(a))


def line(p, slope):
    """y = p.y + slope * (x - p.x), as (point, slope)."""
    return (p, slope)


def meet(l1, l2):
    (p, m), (q, n) = l1, l2
    x = (q[1] - p[1] + m * p[0] - n * q[0]) / (m - n)
    return (x, p[1] + m * (x - p[0]))


def mirror(poly):
    return [((2 * X0 - p[0], p[1]), r) for p, r in reversed(poly)]


diamond_low = (X0, FOLD_Y - GAP / math.cos(math.radians(FOLD)))
wing_low = (X0, APEX_Y - GAP / math.cos(math.radians(HULL)))
d_left = meet(line((X0, TOP_Y), -tan(TOP)), line(diamond_low, tan(FOLD)))
w_tip = meet(line((X0, FOLD_Y), tan(FOLD)), line(wing_low, -tan(HULL)))
w_bottom = meet(line(wing_low, -tan(HULL)), ((0, WING_Y), 0))
w_top = meet(line((X0, FOLD_Y), tan(FOLD)), line(w_bottom, tan(SIDE)))
g_left = meet(line((X0, APEX_Y), -tan(HULL)), ((0, BASE_Y), 0))

# Corners as (point, fillet radius), clockwise on screen; radii measured once from the raster's corner rounding.
diamond = [((X0, TOP_Y), 8), ((2 * X0 - d_left[0], d_left[1]), 2.5), (diamond_low, 16), (d_left, 2.5)]
wing = [(w_top, 8), (w_tip, 1.5), (w_bottom, 10)]
fold = [((X0, APEX_Y), 9), ((2 * X0 - g_left[0], BASE_Y), 4), (g_left, 4)]


def rounded(poly):
    """Path `d` for a polygon whose corners are filleted with circular arcs."""
    n, out = len(poly), []
    for i in range(n):
        (v, rad), prev, nxt = poly[i], poly[i - 1][0], poly[(i + 1) % n][0]
        d1 = ((v[0] - prev[0]) / math.dist(v, prev), (v[1] - prev[1]) / math.dist(v, prev))
        d2 = ((nxt[0] - v[0]) / math.dist(v, nxt), (nxt[1] - v[1]) / math.dist(v, nxt))
        turn = math.acos(max(-1, min(1, d1[0] * d2[0] + d1[1] * d2[1])))
        t = rad * math.tan(turn / 2)
        p_in, p_out = (v[0] - d1[0] * t, v[1] - d1[1] * t), (v[0] + d2[0] * t, v[1] + d2[1] * t)
        sweep = 1 if d1[0] * d2[1] - d1[1] * d2[0] > 0 else 0
        out.append(('M' if i == 0 else 'L') + pt(p_in))
        out.append(f'A{num(rad)} {num(rad)} 0 0 {sweep} {pt(p_out)}')
    return ''.join(out) + 'Z'


# --- Lettering ---------------------------------------------------------------------------------------------------
# One baseline, x-height and ascender; rounds overshoot by one unit. Stems are 31 wide; bowls are superelliptic
# quadrants: a cubic whose handles reach K of the way to the quadrant's box corner (an ellipse is 0.552).
BASE, XH, ASC = 152, 55, 11
K_OUT, K_IN = 0.6, 0.56


class Pen:
    def __init__(self, start):
        self.d, self.at = 'M' + pt(start), start

    def to(self, p):
        if num(p[1]) == num(self.at[1]):
            self.d += 'H' + num(p[0])
        elif num(p[0]) == num(self.at[0]):
            self.d += 'V' + num(p[1])
        else:
            self.d += 'L' + pt(p)
        self.at = p
        return self

    def curve(self, c1, c2, p):
        self.d += 'C' + ' '.join(pt(c) for c in (c1, c2, p))
        self.at = p
        return self

    def quad(self, p, corner, k=K_OUT):
        """A superelliptic quadrant from here to `p`, inside the box whose far corner is `corner`."""
        a = self.at
        return self.curve((a[0] + k * (corner[0] - a[0]), a[1] + k * (corner[1] - a[1])),
                          (p[0] + k * (corner[0] - p[0]), p[1] + k * (corner[1] - p[1])), p)

    def close(self):
        return self.d + 'Z'


def h(x):
    """Stem x .. x+31, arch to the leg x+70 .. x+101; the arch leaves the stem at y 85, under a notch."""
    cx = x + 50.5
    return (Pen((x, BASE)).to((x, ASC)).to((x + 31, ASC)).to((x + 31, 85))
            .quad((cx, 53), (x + 31, 53)).quad((x + 101, 100), (x + 101, 53))
            .to((x + 101, BASE)).to((x + 70, BASE)).to((x + 70, 100))
            .quad((cx, 82), (x + 70, 82), K_IN).quad((x + 31, 100), (x + 31, 82), K_IN)
            .to((x + 31, BASE)).close())


def e(cx):
    """A ring 98 wide, a bar at y 93 .. 111, and the lower stroke ending in a flat terminal cut at cx+43."""
    pen = (Pen((cx + 49, 111)).to((cx - 17, 111)).quad((cx + 2, 129), (cx - 17, 129), K_IN)
           .to((cx + 31, 129)).to((cx + 43, 125)).to((cx + 43, 148))
           .curve((cx + 33, 153), (cx + 18, 154), (cx, 154))
           .quad((cx - 49, 103), (cx - 49, 154)).quad((cx, 52), (cx - 49, 52)).quad((cx + 49, 103), (cx + 49, 52)))
    counter = (Pen((cx - 17.5, 93)).to((cx + 19.5, 93))
               .quad((cx + 1, 74), (cx + 19.5, 74), K_IN).quad((cx - 17.5, 93), (cx - 17.5, 74), K_IN))
    return pen.close() + counter.close()


def l(x):
    return Pen((x, ASC)).to((x + 31, ASC)).to((x + 31, BASE)).to((x, BASE)).close()


def o(cx):
    outer = (Pen((cx, 52)).quad((cx + 54.5, 103), (cx + 54.5, 52), K_IN).quad((cx, 154), (cx + 54.5, 154), K_IN)
             .quad((cx - 54.5, 103), (cx - 54.5, 154), K_IN).quad((cx, 52), (cx - 54.5, 52), K_IN))
    inner = (Pen((cx + 0.5, 80)).quad((cx - 22, 102.5), (cx - 22, 80), K_IN).quad((cx + 0.5, 125), (cx - 22, 125), K_IN)
             .quad((cx + 23, 102.5), (cx + 23, 125), K_IN).quad((cx + 0.5, 80), (cx + 23, 80), K_IN))
    return outer.close() + inner.close()


def u(x):
    """Two stems 31 wide joined by a bowl; symmetric, with no spur."""
    cx = x + 49.5
    return (Pen((x, XH)).to((x + 31, XH)).to((x + 31, 111.8))
            .quad((cx, 128), (x + 31, 128), K_IN).quad((x + 68, 111.8), (x + 68, 128), K_IN)
            .to((x + 68, XH)).to((x + 99, XH)).to((x + 99, 115))
            .quad((cx, 154), (x + 99, 154)).quad((x, 115), (x, 154)).close())


def s(cx, cy):
    """The upper half from the spine's lower edge round to its upper edge, then the same half turned 180 degrees."""
    half = [  # (c1, c2, end) cubics, then straight runs as (None, None, end), from the spine's lower edge (cx, cy+13.5)
        ((cx - 26, cy + 8), (cx - 42, cy - 0.5), (cx - 42, cy - 18.5)),     # spine's lower edge to the outer left
        ((cx - 42, cy - 39), (cx - 24, cy - 51.5), (cx + 3, cy - 51.5)),    # over the top
        ((cx + 20, cy - 51.5), (cx + 32, cy - 49), (cx + 36, cy - 43)),     # into the terminal's top
        (None, None, (cx + 34, cy - 25.5)),                                 # the terminal cut
        (None, None, (cx + 20, cy - 29)),                                   # the terminal's lower edge
        ((cx + 2, cy - 30), (cx - 10.5, cy - 27.5), (cx - 10.5, cy - 21.5)),  # the upper counter
        ((cx - 10.5, cy - 17), (cx - 7, cy - 14.5), (cx, cy - 13.5)),       # into the spine's upper edge
    ]
    turn = lambda p: (2 * cx - p[0], 2 * cy - p[1])
    pen = Pen((cx, cy + 13.5))
    for part in (half, [tuple(turn(c) if c else None for c in seg) for seg in half]):
        for c1, c2, end in part:
            pen.to(end) if c1 is None else pen.curve(c1, c2, end)
    return pen.close()


LETTERING = ''.join([h(312), e(464), e(563), l(615), h(655), o(813), u(872), s(1018, 103.5), e(1113)])
SYMBOL_INK = rounded(diamond) + rounded(wing) + rounded(mirror(wing))
SYMBOL_FOLD = rounded(fold)

if __name__ == '__main__':
    if len(sys.argv) != 2:
        sys.exit('Usage: python3 build-wheelhouse-svg.py <out-dir>')
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    style = ('<style>.ink{fill:var(--wh-logo-ink,%s)}.fold{fill:var(--wh-logo-fold,%s)}%%s</style>' % (INK, FOLD))
    dark = '@media (prefers-color-scheme:dark){.ink{fill:var(--wh-logo-ink,%s)}}' % INK_DARK
    sym = f'<path class="ink" d="{SYMBOL_INK}"/><path class="fold" d="{SYMBOL_FOLD}"/>'
    svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="%s">'
    files = {
        # The symbol: the lockup's left 308 units, the boat centred in it.
        'wheelhouse-symbol.svg': f'{svg % "0 0 308 163"}{style % ""}<g id="symbol">{sym}</g></svg>\n',
        # The lockup: the boat, then the lettering from x 312, on the raster's 1,173 x 163 frame.
        'wheelhouse-lockup.svg': f'{svg % "0 0 1173 163"}{style % ""}<g id="symbol">{sym}</g>'
                                 f'<g id="lettering"><path class="ink" d="{LETTERING}"/></g></svg>\n',
        # The tab icon: the boat centred in a square, ink following the browser's colour scheme.
        'favicon.svg': f'{svg % "6 -66.5 296 296"}{style % dark}{sym}</svg>\n',
    }
    for name, body in files.items():
        with open(f'{out}/{name}', 'w') as f:
            f.write(body)
        print(name, len(body.encode()), 'bytes')
