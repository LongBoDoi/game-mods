"""People of the city for Train Street Market, built like hills.villager(): about 1.25 m tall, feet at y = 0, looking to -z."""
import math

from lvgen.clay import Clay, mix

SKIN, HAIR = "#e8b48a", "#2a2020"
LEGS = dict(  # hip height, then hip, knee and foot of the right leg (the left one mirrored); walk: the left leg goes the other way
    stand=(0.42, (0.095, 0.42, 0), (0.095, 0.23, 0), (0.09, 0.04, 0)), walk=(0.42, (0.095, 0.42, 0), (0.095, 0.24, -0.09), (0.09, 0.04, -0.16)),
    sit=(0.27, (0.10, 0.30, 0), (0.13, 0.31, -0.22), (0.11, 0.04, -0.25)), tuck=(0.27, (0.10, 0.30, 0), (0.13, 0.41, -0.16), (0.10, 0.04, -0.13)),  # tuck: the feet close to the stool
    squat=(0.15, (0.10, 0.18, 0.02), (0.18, 0.37, -0.17), (0.12, 0.04, -0.10)), ride=(0.42, (0.10, 0.44, 0), (0.17, 0.36, -0.20), (0.16, 0.14, -0.10)))
ARMS = dict(  # elbow and hand of the right arm and of the left arm, from the hip up
    down=((0.27, 0.20, -0.02), (0.22, 0.06, -0.10)), carry=((0.26, 0.20, -0.10), (0.12, 0.18, -0.27)), wave=((0.32, 0.40, -0.02), (0.36, 0.64, -0.06)), bars=((0.27, 0.24, -0.14), (0.22, 0.24, -0.36)),
    mouth=((0.27, 0.24, -0.12), (0.07, 0.42, -0.25)), hold=((0.25, 0.16, -0.12), (0.10, 0.20, -0.28)), push=((0.24, 0.22, -0.16), (0.18, 0.26, -0.36)), pole=((0.26, 0.42, -0.04), (0.17, 0.42, -0.16)),
    reach=((0.24, 0.24, -0.18), (0.12, 0.19, -0.42)), chin=((0.22, 0.18, -0.17), (0.05, 0.43, -0.21)), hips=((0.37, 0.20, 0.03), (0.20, 0.07, -0.05)), lap=((0.25, 0.17, -0.06), (0.08, 0.08, -0.23)), sill=((0.27, 0.22, -0.06), (0.11, 0.21, -0.20)))


def person(shirt="#3f7fa8", trousers="#2f3a52", hair="short", hat=None, legs="stand", arms="down", left=None, dress=None, skin=SKIN, hair_colour=HAIR, shoes="#3a2c26", band=None):
    """hair: short, bob, tail, bun or none. hat: a colour for a conical hat, ("cap", colour) or ("helmet", colour). arms: of ARMS; left: the left arm, if it does something else.
    dress: colour of a skirt down to the knees, or ("long", colour) for an áo dài. band: a stripe round the shirt."""
    c = Clay()
    y, *leg = LEGS[legs]
    for s in (-1, 1):
        path = [(x * s, h, z * (s if legs == "walk" else 1)) for x, h, z in leg]
        c.tube(path, [0.088, 0.078, 0.062], trousers, 7).ball((path[2][0], 0.032 if legs != "ride" else path[2][1] - 0.02, path[2][2] - 0.04), (0.065, 0.04, 0.105), shoes, 1)
    c.lathe([(0.165, y), (0.195, y + 0.10), (0.18, y + 0.30), (0.10, y + 0.42), (0, y + 0.44)], shirt, 12, squash=0.8)
    if band:
        c.lathe([(0.197, y + 0.13), (0.206, y + 0.17), (0.200, y + 0.21)], band, 12, squash=0.82)
    if dress:
        long, colour = (True, dress[1]) if isinstance(dress, tuple) else (False, dress)
        if legs == "sit":
            c.ball((0, y + 0.05, -0.12), (0.20, 0.075, 0.20), colour, 2, box=0.8)
        else:
            c.lathe([(0.24, 0.10 if long else 0.20), (0.23, 0.22), (0.19, y + 0.02), (0.18, y + 0.10)], colour, 14, squash=0.8)
    for s, pose in ((1, arms), (-1, left or arms)):
        (ex, ey, ez), (hx, hy, hz) = ARMS[pose]
        c.tube([(0.15 * s, y + 0.34, 0), (ex * s, y + ey, ez), (hx * s, y + hy, hz)], [0.060, 0.054, 0.045], [shirt, shirt if dress and isinstance(dress, tuple) else skin], 7).ball((hx * s, y + hy, hz), 0.050, skin, 1)
    h = y + 0.60
    c.ball((0, h, 0), (0.185, 0.19, 0.18), skin, 2)
    if hair != "none":
        c.ball((0, h + 0.035, 0.040), (0.197, 0.187, 0.178), hair_colour, 2)
    if hair == "bob":
        c.ball((0, h - 0.04, 0.070), (0.198, 0.165, 0.135), hair_colour, 2)
    elif hair == "tail":
        c.ball((0, h + 0.06, 0.215), (0.05, 0.05, 0.05), "#e23a6a", 1).tube([(0, h + 0.06, 0.22), (0, h - 0.02, 0.29), (0, h - 0.16, 0.27)], [0.055, 0.06, 0.02], hair_colour, 7)
    elif hair == "bun":
        c.ball((0, h + 0.13, 0.14), 0.085, hair_colour, 2)
    for s in (-1, 1):
        c.ball((0.07 * s, h + 0.01, -0.17), (0.022, 0.032, 0.015), "#1d1a1a", 1).ball((0.115 * s, h - 0.05, -0.145), (0.032, 0.020, 0.015), "#f29a86", 1)
    if isinstance(hat, str):
        c.lathe([(0, h + 0.10), (0.37, h + 0.05), (0.38, h + 0.065), (0.20, h + 0.22), (0.02, h + 0.36), (0, h + 0.36)], ["#b7995e", "#c9ab6c", hat, mix(hat, "#ffffff", 0.15), hat], 16)
    elif hat:
        kind, colour = hat
        c.lathe([(0.205, h + 0.03), (0.215, h + 0.08), (0.18, h + 0.18), (0.10, h + 0.235), (0, h + 0.245)], colour, 14, gloss=0.7 if kind == "helmet" else 0.15)
        c.ball((0, h + 0.075, -0.20), (0.13, 0.014, 0.09), mix(colour, "#000000", 0.25), 1)
    return c


def stool(colour="#2f6fd0", h=0.25):
    """A low plastic stool."""
    c = Clay().lathe([(0.135, h - 0.035), (0.14, h - 0.01), (0.12, h), (0, h)], colour, 10, gloss=0.4)
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        c.tube([(0.15 * math.cos(a), 0, 0.15 * math.sin(a)), (0.11 * math.cos(a), h - 0.02, 0.11 * math.sin(a))], 0.022, colour, 5)
    return c
