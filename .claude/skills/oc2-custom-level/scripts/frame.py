"""Does the whole kitchen fit between the order tickets and the coin and clock panels, and how far does the camera see?
  scripts/py frame.py HALF_WIDTH HALF_DEPTH                  the best camera z for each distance
  scripts/py frame.py HALF_WIDTH HALF_DEPTH DISTANCE CAM_Z   one camera (m_minDistance and its m_LocalPosition z)
Metres from the origin to the outer edge of the outer stations: 25 x 15 tiles -> 15 9.
The pack's template camera: height 24, pitch 60, field of view 40, 16:9, following the chefs by up to 0.5 m."""
import math
import sys

UP, FW = (0.0, 0.5, math.sqrt(0.75)), (0.0, -math.sqrt(0.75), 0.5)
T, ASPECT = math.tan(math.radians(20)), 16 / 9
TICKETS, PANELS = 0.17, 0.87  # shares of the picture's height: tickets end, coin and clock panels begin
NEARER = 0.6  # the game's camera stands this much nearer than m_minDistance (measured on a photo)
dot = lambda a, b: sum(x * y for x, y in zip(a, b))


def camera(z, distance, follow=0.0):
    s = dot((0, 24, z), UP) + follow
    return [s * u - f * (distance - NEARER) for u, f in zip(UP, FW)]


def view(point, cam):
    """Where a point is in the picture: shares of its width and height, from the top left."""
    d = [p - c for p, c in zip(point, cam)]
    depth = dot(d, FW)
    return 0.5 + d[0] / (2 * T * ASPECT * depth), 0.5 - dot(d, UP) / (2 * T * depth)


def ground(cam, side, y=0.0):
    """x and z where the picture's upper (side 1) or lower (-1) right corner meets the ground at height y."""
    ray = [f + u * side * T for f, u in zip(FW, UP)]
    k = (y - cam[1]) / ray[1]
    return k * T * ASPECT, cam[2] + k * ray[2]


def fit(hw, hd, distance, z):
    top = view((0, 1.1, hd), camera(z, distance, -0.5))[1]  # pots on the top row, camera at its lowest
    bottom = view((0, 0.55, -hd), camera(z, distance, 0.5))[1]
    left = view((-hw, 0.55, -hd), camera(z, distance))[0]
    return top, bottom, left


def line(hw, hd, distance, z):
    top, bottom, left = fit(hw, hd, distance, z)
    (fx, fz), (_, nz) = ground(camera(z, distance, 0.5), 1), ground(camera(z, distance, -0.5), -1)
    ok = top >= TICKETS and bottom <= PANELS and left >= 0.02
    return f"distance {distance:g} z {z:.2f}: kitchen from {top:.1%} to {bottom:.1%} of the height, side margin {left:.1%}; sees x +-{fx:.1f}, z {nz:.1f}..{fz:.1f} m  {'OK' if ok else 'DOES NOT FIT'}"


if __name__ == "__main__":
    a = [float(v) for v in sys.argv[1:]]
    if len(a) == 4:
        print(line(*a))
    elif len(a) == 2:
        for distance in range(28, 45):
            z = min((k / 20 for k in range(-400, -200)), key=lambda z: abs((fit(*a, distance, z)[0] - TICKETS) - (PANELS - fit(*a, distance, z)[1])))
            print(line(*a, distance, z))
    else:
        sys.exit(__doc__)
