"""The lantern folk of Lantern Festival: small round fish that walk on their fins, each with a lamp on its forehead, dressed up for the festival, and the
lanterns they carry. They stand on y = 0 and look to the chef (-z); about 1.5 m high."""
import math

import numpy as np

from lvgen.scenery import lights
from lvgen.clay import GLOW, TAU, Clay, mix
from lvgen.dishes.looks_turtleback import eyes

GOLD = "#ffc23a"


def star_lantern(size=0.42, colours=("#ff4a26", "#ff9a2e", "#fff0a0"), stick=0.9):
    """The star of the mid-autumn festival in its hoop, standing up, on a stick that ends in the origin."""
    c = Clay().tube([(0, 0, 0), (0, stick, 0)], 0.03, "#c99a5a", 6)
    face = Clay().put(lights.star(size, size * 0.22, colours), (0, 0, 0)).put(lights.star(size, size * 0.22, colours), roll=180)
    a = np.linspace(0, TAU, 21)
    face.tube([(size * 1.02 * math.cos(q), 0, size * 1.02 * math.sin(q)) for q in a], size * 0.06, GOLD, 6, 0.6, cap=False)
    for k in range(10):
        face.ball((size * 1.12 * math.cos(k * TAU / 10), 0, size * 1.12 * math.sin(k * TAU / 10)), size * 0.09, ("#ff4f9a", "#5ff0ff")[k % 2], 1, gloss=GLOW)
    return c.put(face, (0, stick + size * 0.85, size * 0.3), pitch=-52)  # it leans back, towards the camera


def carp_lantern(size=0.5, colours=("#ff5a2e", "#ffb02e", "#fff0a0"), stick=0.9):
    """A paper carp lit from inside that swims to the right on its stick."""
    c = Clay().tube([(0, 0, 0), (0, stick, 0)], 0.03, "#c99a5a", 6)
    x = np.linspace(-0.5, 0.55, 9)
    r = [0.05, 0.13, 0.21, 0.27, 0.29, 0.28, 0.24, 0.17, 0.06]
    fish = Clay().tube([(size * q, 0, 0) for q in x], [size * q for q in r], [colours[i % 2] for i in range(8)], 10, GLOW)
    for i in range(3):
        fish.ball((size * (0.02 + 0.16 * (i - 1)), 0, -size * 0.17), (size * 0.07, size * 0.13, size * 0.12), colours[2], 1, gloss=GLOW)
    for s in (-1, 1):
        fish.leaf((-size * 0.46, 0, 0), size * 0.42, size * 0.24, colours[0], yaw=-90 + s * 34, curl=0.1).ball((size * 0.4, size * 0.1, s * size * 0.17), size * 0.065, "#fffdf4", 1, gloss=0.8).ball((size * 0.43, size * 0.12, s * size * 0.21), size * 0.038, "#20202a", 1)
    return c.put(fish, (0, stick + size * 0.3, 0), pitch=-12)


def round_lantern(size=2.4, colours=lights.EMBER, stick=1.25):
    """A paper lantern hanging from the tip of a bent stick."""
    c = Clay().tube([(0, 0, 0), (0.05, stick * 0.8, 0), (0.22, stick, 0), (0.42, stick * 0.97, 0)], [0.035, 0.03, 0.025, 0.018], "#c99a5a", 6)
    return c.put(lights.lantern(0.1, 0.16, colours, 7), (0.42, stick * 0.97 - 0.18 * size, 0), scale=size)


def ring(r, thick, colour, n):
    """A ring of n pieces that stands up and faces -z."""
    return Clay().tube([(r * math.cos(a), r * math.sin(a), 0) for a in np.arange(n + 2) * TAU / n], thick, colour, 6, 0.5, cap=False)  # one piece twice, or a seam would show


def _arm(side, skin, up):
    """A fin as an arm, and where its hand is. up: -1 hanging, 0 level, 1 raised."""
    hand = np.array((side * 0.61, 0.72 + 0.42 * up, -0.3925))
    c = Clay().tube([(side * 0.4, 0.74, -0.08), (side * 0.57, 0.7 + 0.16 * up, -0.2275), hand], [0.1, 0.095, 0.075], skin, 7, 0.4)
    return c.ball(hand, (0.1, 0.09, 0.1), skin, 1, gloss=0.4), hand


def lampling(skin="#f08a4b", belly="#ffe6c4", robe="#b8283c", lamp=lights.GOLD, arms=(0.0, 0.0), holds=(None, None), hat=None):
    """One of the lantern folk. arms: how high the left and the right one (seen by the chef) are raised, -1 to 1; holds: a model in each hand; hat: "cone", "cap" or None."""
    c, dark = Clay(), mix(skin, "#3a1c2c", 0.4)
    # feet, tail, body
    for s in (-1, 1):
        c.ball((s * 0.2, 0.07, -0.14), (0.15, 0.07, 0.2), dark, 1, gloss=0.3)
    c.put(Clay().leaf((0, 0, 0), 0.62, 0.5, mix(skin, dark, 0.35), yaw=0, curl=0.12), (0, 0.42, 0.3), pitch=-38)
    c.ball((0, 0.86, 0), (0.5, 0.5, 0.46), skin, 3, gloss=0.35).ball((0, 0.76, -0.12), (0.4, 0.38, 0.39), belly, 2, gloss=0.3)
    # the festival coat: wide folds at its hem, a gold border, buttons
    fold = lambda a, r, y: (r * (1 + 0.05 * math.sin(9 * a) * (0.62 - y) / 0.5), y)
    c.lathe([(0.5, 0.06), (0.585, 0.09), (0.52, 0.32), (0.455, 0.6)], [GOLD, robe, mix(robe, "#ffffff", 0.1)], 27, gloss=0.25, wobble=fold)
    c.lathe([(0.455, 0.58), (0.485, 0.61), (0.46, 0.65), (0.42, 0.66)], GOLD, 16, gloss=0.6)
    for y, r in ((0.2, 0.55), (0.34, 0.52), (0.48, 0.49)):
        c.ball((0, y, -r), 0.035, GOLD, 1, gloss=0.8)
    # face
    c.put(eyes(0.13, 0.36), (0, 0.86, -0.38), pitch=-28)
    t = np.linspace(-1, 1, 9)
    c.tube([(0.17 * q, 0.79 - 0.075 * (1 - q * q), -0.49 - 0.02 * (1 - q * q)) for q in t], 0.018, "#5a1c28", 5)
    for s in (-1, 1):
        c.ball((s * 0.31, 0.8, -0.4), (0.07, 0.045, 0.04), mix(skin, "#ff5a6a", 0.55), 1)
    # the lamp on its forehead
    c.tube([(0, 1.28, -0.1), (0, 1.56, -0.12), (0, 1.66, -0.3), (0, 1.56, -0.45)], [0.045, 0.035, 0.03, 0.025], skin, 6, 0.4)
    c.ball((0, 1.47, -0.48), 0.13, lamp[1], 2, gloss=GLOW).ball((0, 1.51, -0.53), 0.085, lamp[2], 1, gloss=GLOW)
    if hat == "cone":
        c.lathe([(0.5, 1.12), (0.27, 1.33), (0.03, 1.52), (0, 1.53)], ["#e8cf8a", "#f3dfa4", "#e8cf8a"], 16, gloss=0.2)
    elif hat == "cap":
        c.lathe([(0.4, 1.14), (0.4, 1.28), (0.3, 1.38), (0, 1.4)], [GOLD, robe, robe], 14, gloss=0.3)
    for s, up, thing in zip((-1, 1), arms, holds):
        arm, hand = _arm(s, skin, up)
        c.put(arm)
        if thing:
            c.put(thing, hand)
    return c
