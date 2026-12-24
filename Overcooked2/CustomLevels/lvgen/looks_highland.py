"""What each of Highland Market's own dishes looks like, put together from lvgen.food as in looks.py. x is right, z is away from the chef."""
from lvgen.looks import *  # noqa: F401,F403  the parts, and lay(), soup(), rice_plate()...
from lvgen.clay import mix, rgb


def leaf_mat(r=0.33):
    """The banana leaf, pressed flat: its raised edges would cover small food."""
    return Clay().put(food.leaf_mat(r), scale=(1, 0.2, 1)) if food.DISHES else Clay()


def around(n, r, make, turn=0.0, up=0.0):
    """n of what make(i) makes, on a circle: parts for lay()."""
    return [(make(i), r * math.sin(turn + i * TAU / n), r * math.cos(turn + i * TAU / n), math.degrees(turn + i * TAU / n), up) for i in range(n)]


def wedge(c, turn=30, size=48):
    """The cake without the piece that is cut out at the front right. Its layers show at the cut. A cake has 30 sides: cut between two of them."""
    p, n, col, g = c.arrays()
    out = Clay()
    a = np.degrees(np.arctan2(p[:, :, 0].mean(1), -p[:, :, 2].mean(1)))
    keep = np.abs(a - turn) > size / 2
    out.p, out.n, out.c, out.g = [p[keep]], [n[keep]], [col[keep]], [g[keep]]
    return out


def cut(r, h, colours, turn=30, size=48):
    """The two cut faces for wedge(): colours from the bottom up."""
    c = Clay()
    for s in (-1, 1):
        a = math.radians(turn + s * size / 2)
        d, face = np.array([math.sin(a), 0, -math.cos(a)]), np.array([-s * math.cos(a), 0, -s * math.sin(a)])
        for i, colour in enumerate(colours):
            y0, y1 = h * i / len(colours), h * (i + 1) / len(colours)
            q = [d * 0 + (0, y0, 0), d * r + (0, y0, 0), d * r + (0, y1, 0), d * 0 + (0, y1, 0)]
            c.add([q[0], q[1], q[2]], [face] * 3, colour, 0.2).add([q[0], q[2], q[3]], [face] * 3, colour, 0.2)
    return c


# ---- cakes and breads
def banh_dau_tay():
    c = cake(0.2, 0.1, "#f3d08a", "#fbe6b8", cream="#ffb6c4", layers=[(0.45, "#ffd9e0")])
    return lay(c, *around(7, 0.135, lambda i: strawberry(0.036), up=0.108), (strawberry(0.046), 0, 0, 160, 0.11))


def banh_pho_mai():
    c = lay(wedge(cake(0.21, 0.1, "#ffdf7a", "#ffe99a", layers=[(0.12, "#b5742f")])), (cut(0.205, 0.1, ["#b5742f", "#fff0b0", "#fff4c4", "#ffe58a"]), 0, 0))
    return lay(c, (melted(0.07, "#ffc93c", 2), -0.05, 0.05, 0, 0.1), (cheese(0.09), 0.2, -0.2, -30), (cheese(0.07), 0.05, -0.24, 40))


def banh_pho_mai_dau():
    c = cake(0.21, 0.1, "#fff0c0", "#fff6dc", layers=[(0.12, "#b5742f")])
    c.lathe([(0.19, 0.1), (0.17, 0.112), (0, 0.113)], "#e8364f", 30, gloss=1.0, wobble=lambda a, q, y: (q * (1 + 0.06 * math.sin(5 * a)), y))
    c = lay(wedge(c), (cut(0.205, 0.1, ["#b5742f", "#fff6dc", "#fff6dc", "#ff8fa3"]), 0, 0))
    return lay(c, *around(3, 0.07, lambda i: strawberry(0.04), 0.9, 0.11), (strawberry(0.042), 0.15, -0.22, 40))


def banh_sua():
    c = Clay()
    for i in range(4):
        c.ball(((i - 1.5) * 0.105, 0.072, 0), (0.066, 0.075, 0.115), "#e8a94f", 3, 0.02, i, 0.85, gloss=0.6)
        c.ball(((i - 1.5) * 0.105, 0.04, 0), (0.064, 0.042, 0.112), "#fbe3b0", 2, 0.02, i, 0.8)
    return lay(c, (drizzle(0.19, "#f2a81e", 4, 0.007), 0, 0, 8, 0.138), (dip("#f0a01c", 0.07), 0.2, -0.2))


def banh_tam_giac_mach():
    one = lambda i: Clay().lathe([(0.115, 0), (0.125, 0.012), (0.122, 0.04), (0.105, 0.05), (0, 0.051)], ["#7d5a6e", "#9c7389", "#b48ba0", "#c6a0b4"], 24, gloss=0.2, wobble=lambda a, q, y: (q * (1 + 0.02 * math.sin(6 * a + i)), y))
    return lay(leaf_mat(0.31), (one(0), -0.12, 0.06, 0, 0.006), (one(1), 0.12, 0.08, 0, 0.006), (one(2), 0.0, -0.05, 0, 0.055), (blossoms(6, 0.06, 2), 0.0, -0.05, 0, 0.104),
               *[(blackberry(0.03), x, z) for x, z in ((-0.17, -0.13), (-0.10, -0.19), (0.18, -0.12))], (blossoms(4, 0.05, 4), 0.15, 0.1, 0, 0.055))


def banh_mi_pho_mai():
    c = Clay().put(baguette(0.48), (0, 0, 0.02), yaw=10).put(baguette_lid(0.48), (0, 0.055, 0.02), yaw=10)
    return lay(c, *[(melted(0.062, seed=i), (i - 1.5) * 0.105, 0.02 + (1.5 - i) * 0.018, 0, 0.108) for i in range(4)], (cheese(0.11), -0.12, -0.19, 20), (cheese(0.1), 0.08, -0.2, -25))


def banh_mi_xuc_xich():
    def one(k):
        c = Clay().ball((0, 0.042, 0), (0.2, 0.046, 0.066), "#dd9a45", 3, 0.02, k, 0.85, gloss=0.4).ball((0, 0.06, 0), (0.185, 0.036, 0.046), "#fff0cf", 2, 0.02, k, 0.85)
        return lay(c, (sausage(0.4, 0.034, "#b5432c", 5, 0.03), 0, 0, 0, 0.066), (drizzle(0.15, "#ffc21c", 5, 0.005), 0, 0.0, 0, 0.128, 0.92))
    return lay(Clay(), (one(1), 0, 0.09, 6), (one(2), 0, -0.09, -4))


def banh_tao_mat_ong():
    c = cake(0.2, 0.085, "#d08f3f", "#f2c46c")
    return lay(c, *around(7, 0.115, lambda i: apple_slices(3, 0.066, 0.034), up=0.078), (melted(0.06, "#f0a01c", 1), 0, 0, 0, 0.09), (apple(0.05), 0.24, -0.18))


def banh_rung_den():
    c = cake(0.2, 0.115, "#3b1d10", "#5a2f18", cream="#fffaf0", layers=[(0.35, "#fffaf0"), (0.65, "#c3142d")])
    return lay(c, *around(7, 0.145, lambda i: Clay().put(swirl(0.03)).ball((0, 0.062, 0), 0.022, "#c3142d", 2, gloss=1.0), up=0.124), (chocolate(4, 0.036), 0.0, 0.0, 30, 0.126))


def banh_socola():
    one = lambda: Clay().ball((0, 0.04, 0), (0.088, 0.042, 0.088), "#4a2413", 3, 0.03, 3, 0.35).ball((0, 0.076, 0), (0.086, 0.012, 0.086), "#6e3a20", 2, 0, 0, 0.4, gloss=0.9)
    return lay(Clay(), *[(one(), x, z, yaw, up) for x, z, yaw, up in ((-0.1, 0.09, 5, 0), (0.1, 0.09, -8, 0), (-0.1, -0.1, -4, 0), (0.1, -0.1, 7, 0), (0.0, 0.0, 38, 0.085))], (drizzle(0.11, "#fff0dc", 4, 0.006), 0, 0, 38, 0.172))


def banh_trung_sua():
    def tart(k):
        c = pie("#ffd23c", r=0.095, lattice=False)
        return lay(c, *[(Clay().ball((0, 0, 0), (s, 0.003, s * 0.8), "#a8571a", 1), x * 0.05, z * 0.05, 0, 0.034) for x, z, s in ((0.3, 0.4, 0.016), (-0.6, -0.1, 0.02), (0.2, -0.6, 0.013))])
    return lay(Clay(), (tart(0), -0.115, 0.085), (tart(1), 0.115, 0.09, 80), (tart(2), 0.0, -0.105, 200))


def banh_man_mat_ong():
    wob = lambda a, q, y: (q * (1 + 0.045 * math.sin(10 * a) * (q > 0.12)), y)
    c = Clay().lathe([(0.055, 0.105), (0.06, 0.02), (0.08, 0), (0.2, 0), (0.215, 0.03), (0.2, 0.085), (0.15, 0.12), (0.09, 0.122), (0.055, 0.105)], ["#a8602a", "#a8602a", "#a8602a", "#b8702f", "#cf8a3f", "#dc9c4c", "#dc9c4c", "#c9863a"], 40, gloss=0.35, wobble=wob)
    c.lathe([(0.185, 0.1), (0.15, 0.128), (0.09, 0.13), (0.06, 0.112)], "#f5b534", 40, gloss=1.0, wobble=lambda a, q, y: (q * (1 + 0.08 * math.sin(7 * a) * (q > 0.16)), y))
    return lay(c, *around(6, 0.12, lambda i: cherry(0.024, 1), 0.3, 0.126), (cherry(0.032), 0.2, -0.2, 20), (cherry(0.032), -0.19, -0.2, -30))


# ---- drinks
def nuoc_tao():
    return drink("#e3d95a", (ice(4, 0.05, 11), 0, 0, 0, -0.02), foam="#f2f0a8", straw="#d9342b", rim=apple_slices(3, 0.07, 0.03))


def nuoc_nho():
    return drink("#6a2470", (ice(4, 0.05, 12), 0, 0, 0, -0.02), foam="#a45ab0", straw="#7cc04f", rim=grapes(9, 0.024, "#7a3590", 0.11))


def tra_dao_mat_ong():
    return drink("#d9782a", (ice(3, 0.045, 13), 0, 0, 0, -0.02), (peach(0.06), 0.02, -0.01, 60, 0.02), layers=[(0.25, "#ffc02e")], foam="#f7b06a", straw="#ffffff", rim=peach(0.075, 0.02))


def dau_lac():
    return drink("#ee4a56", (ice(3, 0.05, 14), 0, 0, 0, -0.02), (strawberry(0.04), 0.0, -0.03, 150, 0.03), layers=[(0.24, "#ffc02e"), (0.34, "#f98a4a")], foam="#ff9a9f", straw="#ffffff")


def cam_mat_ong():
    return drink("#ffa726", (ice(4, 0.05, 15), 0, 0, 0, -0.02), (herbs(3, 0.07, 41), 0.0, -0.02, 0, 0.03), layers=[(0.3, "#f07f12")], foam="#ffd27a", straw="#7cc04f", rim=orange(0.085, 0.016))


def sinh_to_dau_tam():
    return drink("#8d5fb0", (blackberry(0.036), -0.03, -0.02), (blackberry(0.032), 0.045, -0.03, 60), foam="#e3cdf2", straw="#ffffff")


def sinh_to_man():
    return drink("#f07a92", (cherry(0.028), 0.0, -0.03, 10), foam="#ffe0e6", straw="#c3142d")


def sinh_to_dao():
    return drink("#ffc49a", (peach(0.06), -0.01, 0.0, 40, 0.004), foam="#fff1e2", straw="#ff8f46", rim=peach(0.075, 0.02))


def sua_chua_nho():
    return drink("#fbf7ff", *[(Clay().ball((0, 0.02, 0), 0.024, "#7a3590", 2, gloss=0.9), x, z) for x, z in ((-0.045, -0.01), (0.01, -0.045), (0.02, 0.02))], foam="#ffffff", layers=[(0.3, "#8a45a0"), (0.42, "#cda6dc")], straw="#7a3590")


def nuoc_tao_nho():
    return drink("#e3d95a", (ice(3, 0.045, 16), 0, 0, 0, -0.02), layers=[(0.42, "#7a2f80"), (0.52, "#b0846a")], foam="#f2f0a8", straw="#ffffff", rim=apple_slices(3, 0.07, 0.03))


def sinh_to_rung():
    return drink("#d8324a", (blackberry(0.034), 0.035, -0.02), (strawberry(0.04), -0.035, -0.02, 150, 0.004), layers=[(0.45, "#4f2468"), (0.55, "#97294f")], foam="#ff9fb0", straw="#7cc04f")


# ---- fruit on a plate
def dia_trai_cay_rung():
    return lay(leaf_mat(0.3), (grapes(16, 0.027, "#6a2c86", 0.2), 0.09, 0.09, 70, 0.006), *[(strawberry(0.05), x, z, yaw, 0.006) for x, z, yaw in ((-0.17, 0.05, 20), (-0.08, 0.12, -40), (-0.09, 0.0, 170))],
               *[(blackberry(0.042), x, z, 0, 0.006) for x, z in ((-0.08, -0.14), (0.02, -0.17), (0.0, -0.08), (0.11, -0.12), (0.17, -0.05))])


def dia_tao_dao():
    return lay(Clay(), (leaf_mat(0.3), 0, 0), (apple_slices(7, 0.085, 0.045), -0.02, 0.12, 4, 0.02), (apple_slices(6, 0.08, 0.045, "#7fb53c"), 0.0, 0.02, -4, 0.03),
               *[(peach(0.085, 0.022), -0.14 + 0.09 * i, -0.12 - 0.012 * (i % 2), 10 * i, 0.004) for i in range(4)])


def da_bao_dau():
    c = soup("#ffd3dc", trim="#7ec8e3", body="#eaf6fb")
    c.ball((0, 0.2, 0.01), (0.2, 0.12, 0.19), "#e9f7ff", 3, 0.07, 5, gloss=0.7, spots=("#c4e6f7", 0.25))
    over = lambda a, q, y: (q * (1 + 0.16 * math.sin(5 * a)), 0.217 + 0.124 * math.sqrt(1 - min(0.9, (q * (1 + 0.16 * math.sin(5 * a)) / 0.2) ** 2)))
    c.lathe([(0.145, 0), (0.11, 0), (0.06, 0), (0, 0)], "#e8364f", 30, gloss=1.0, wobble=over)  # syrup that runs down the ice
    return lay(c, (strawberry(0.05), 0.0, 0.0, 160, 0.335), *[(peach(0.075, 0.02), x, z, yaw, 0.2) for x, z, yaw in ((-0.17, -0.09, -50), (0.17, -0.09, 50), (0.0, -0.19, 0))], *[(strawberry(0.036), x, z, 90, 0.185) for x, z in ((-0.1, -0.17), (0.1, -0.17))])


# ---- rice and breakfasts
rashers = lambda n=3, length=0.26: lay(Clay(), *[(bacon(length, seed=i), 0.004 * i, (i - (n - 1) / 2) * 0.078, 2 * (-1) ** i) for i in range(n)])
links = lambda n=3, length=0.22: lay(Clay(), *[(sausage(length), 0, (i - (n - 1) / 2) * 0.078, 5 * (-1) ** i) for i in range(n)])


def com_ca_hoi():
    return rice_plate((salmon(0.27, 0.12), 0.08, -0.09, 14, 0.004), (cucumber(0.05), 0.12, 0.1, 0, 0), (cucumber(0.05), 0.19, 0.05, 0, 0.008), (cucumber(0.05), 0.2, 0.13, 0, 0.004), (scallion(8, 0.08, 41), -0.12, 0.07, 0, 0.115))


def com_ba_chi():
    return rice_plate((rashers(4, 0.27), 0.07, -0.09, 14, 0.004), (tomato(0.054), 0.12, 0.11, 0, 0), (tomato(0.054), 0.2, 0.07, 30, 0.008), (scallion(8, 0.08, 42), -0.12, 0.07, 0, 0.115))


def com_trung_ba_chi():
    return rice_plate((fried_egg(0.125, 3), 0.13, 0.06, 0, 0.008), (rashers(3, 0.29), 0.0, -0.14, 6, 0.004), (herbs(3, 0.09, 43), -0.12, 0.08, 0, 0.115))


def com_xuc_xich():
    return rice_plate((links(3), 0.09, -0.08, 22, 0), (cucumber(0.05), -0.2, -0.12, 0, 0), (cucumber(0.05), -0.14, -0.17, 0, 0.008), (cucumber(0.05), -0.06, -0.19, 0, 0.004), (drizzle(0.08, "#d8301c", 3, 0.006), 0.09, -0.08, 22, 0.07), (scallion(8, 0.08, 44), -0.12, 0.07, 0, 0.115))


def com_trau():
    return rice_plate((meat_slices(6, "#5e2a1c", "#8a4530", 0.095, 0.045), 0.1, -0.05, 30, 0.004), (tomato(0.054), -0.18, -0.13, 0, 0), (tomato(0.054), -0.1, -0.18, 40, 0.008), (chilli(0.08), 0.12, 0.13, 30), (herbs(2, 0.09, 45), 0.05, 0.17, 20), tint="#fff4d2")


def com_trau_trung():
    return rice_plate((lettuce(4, 0.15, 46, spread=200), 0.12, -0.02, 130), (meat_slices(5, "#5e2a1c", "#8a4530", 0.09, 0.045), 0.12, 0.03, 60, 0.02), (fried_egg(0.115, 6), 0.03, -0.14, 0, 0.012), (scallion(7, 0.08, 47), -0.12, 0.08, 0, 0.115), tint="#fff4d2")


def op_la_xuc_xich():
    return lay(iron_plate(), (fried_egg(0.12, 1), -0.09, 0.08, 0, 0.014), (fried_egg(0.12, 5), 0.08, 0.1, 70, 0.02), (links(2, 0.24), -0.03, -0.12, 10, 0.014), (tomato(0.055), 0.19, -0.06, 0, 0.016), (tomato(0.05), 0.15, -0.14, 30, 0.02), (scallion(8, 0.16, 48), 0, 0.09, 0, 0.034))


def op_la_ba_chi():
    return lay(iron_plate(), (fried_egg(0.12, 2), -0.08, 0.1, 40, 0.014), (fried_egg(0.12, 7), 0.09, 0.08, 0, 0.02), (rashers(3, 0.3), 0.0, -0.11, -8, 0.014), (lettuce(4, 0.13, 49, spread=140), 0.17, -0.02, 90, 0.02), (scallion(7, 0.16, 50), 0, 0.09, 0, 0.034))


def bua_sang():
    return lay(Clay(), (fried_egg(0.13, 8), 0.01, 0.02, 0, 0.03), (rashers(3, 0.24), -0.18, 0.02, 84, 0.004), (links(2, 0.22), 0.17, 0.02, 86, 0), *[(tomato(0.054), -0.1 + 0.1 * i, -0.18, 30 * i, 0.004 * i) for i in range(3)], (herbs(3, 0.09, 51), 0.0, 0.16))


def ca_hoi_ap_chao():
    return lay(Clay(), (lettuce(6, 0.22, 52, spread=330), 0, 0.02, 0, 0, (1, 0.3, 1)), (salmon(0.3, 0.13), -0.02, 0.07, 8, 0.03), (salmon(0.3, 0.13), 0.02, -0.07, 4, 0.035), *[(tomato(0.05), 0.22 * math.sin(k), -0.21 * math.cos(k), 0, 0.012) for k in (-1.1, -0.4, 0.3, 1.0)], (herbs(3, 0.09, 53), 0, 0.0, 0, 0.1))


def trau_xao():
    return lay(Clay(), (lettuce(6, 0.21, 54, spread=330), 0, 0.03, 0, 0, (1, 0.3, 1)), (stew_bits(12, 0.13, "#5e2a1c", 55, 0.042), 0, 0.02, 0, 0.02), (meat_slices(5, "#6b2f1f", "#8f4a34", 0.085, 0.045), 0, 0.0, 14, 0.07), *[(cucumber(0.05), 0.21 * math.sin(k), -0.2 * math.cos(k), 0, 0.006) for k in (-1.0, -0.45, 0.1, 0.65)],
               (chilli(0.08), 0.04, 0.07, 40, 0.13))


def ca_hoi_hap():
    return lay(leaf_mat(0.33), (salmon(0.34, 0.15, "#f79a72", "#ffe2cc"), 0.0, 0.0, 8, 0.008, 1.1), *[(tomato(0.056), -0.16 + 0.1 * i, -0.15 + 0.012 * i, 20 * i, 0.012 + 0.006 * (i % 2)) for i in range(4)], *[(tomato(0.05), 0.1 * i - 0.05, 0.15, 0, 0.012) for i in range(2)],
               (scallion(12, 0.13, 56), 0, 0.0, 0, 0.074), (herbs(3, 0.1, 57), -0.03, 0.02, 0, 0.078))


def cha_trung_hap():
    c = lay(wedge(cake(0.2, 0.1, "#a86a4a", "#ffc53a", layers=[(0.3, "#8a4a34"), (0.62, "#8a4a34")])), (cut(0.197, 0.1, ["#a86a4a", "#9a5a3e", "#a86a4a", "#ffc53a"]), 0, 0))
    return lay(c, (scallion(12, 0.14, 58), -0.03, 0.04, 0, 0.102), (herbs(3, 0.1, 59), -0.04, 0.05, 0, 0.106), (chilli(0.08), 0.2, -0.2, -20))


# ---- from the fryer
def cha_khoai():
    return lay(leaf_mat(0.31), *[(patty(0.115, 0.024, "#e2ab3e", i, "#a8651d", 0.2), x, z, 40 * i, up, (1, 1, 0.78)) for i, (x, z, up) in enumerate(((-0.12, 0.09, 0.006), (0.12, 0.1, 0.006), (-0.12, -0.08, 0.006), (0.11, -0.07, 0.006), (0.0, 0.02, 0.045)))], (scallion(14, 0.2, 60), 0, 0, 0, 0.062),
               (dip("#d8661e", 0.08), 0.0, -0.21))


def khoai_vien_pho_mai():
    ball = lambda i: Clay().ball((0, 0.056, 0), 0.058, "#e09a34", 3, 0.05, i, gloss=0.3, spots=("#a8571a", 0.2))
    half = Clay().lathe([(0, 0.0), (0.045, 0.012), (0.058, 0.05), (0.056, 0.056), (0.046, 0.056), (0.034, 0.057), (0, 0.06)], ["#e09a34", "#e09a34", "#c67a24", "#fff0b8", "#ffd23c", "#ffe27a"], 18, gloss=0.6)
    return lay(Clay(), *around(5, 0.13, ball, 0.5, 0.01), (ball(9), 0.0, 0.02, 0, 0.055), (half, 0.03, -0.18, 0, 0.004), (melted(0.05, seed=3), 0.09, -0.22, 0, 0.002))


def cha_ngo():
    one = lambda i: lay(patty(0.095, 0.026, "#eab03a", i, "#b8701d", 0.12), (corn_bits(16, 0.075, i), 0, 0, 0, 0.034))
    return lay(leaf_mat(0.31), *around(4, 0.135, one, 0.78, 0.006), (one(7), 0, 0, 20, 0.044), (scallion(10, 0.18, 62), 0, 0, 0, 0.06))


def ga_ran():
    crisp = lambda i: Clay().ball((0, 0.05, 0), (0.09, 0.052, 0.07), "#d98a2c", 3, 0.13, i, 0.85, gloss=0.35, spots=("#8f4a14", 0.24))
    return lay(Clay(), (crisp(1), -0.12, 0.08, 20, 0.01), (crisp(2), 0.1, 0.1, -30, 0.01), (drumstick("#cf7a22"), -0.11, -0.08, 30, 0.008, 1.2), (drumstick("#cf7a22"), 0.1, -0.075, -35, 0.008, 1.2), (crisp(3), 0.0, 0.02, 80, 0.075))


def ca_hoi_chien_xu():
    def finger(i):
        c = Clay().ball((0, 0.036, 0), (0.125, 0.036, 0.038), "#dc9a38", 3, 0.06, i, 0.6, spots=("#a8601a", 0.24))
        return c.ball((0.122, 0.036, 0), (0.012, 0.028, 0.03), "#f58a5c", 1, box=0.6)
    return lay(leaf_mat(0.31), *[(finger(i), -0.05, -0.13 + 0.085 * i, 6 * (-1) ** i, 0.006) for i in range(4)], (finger(6), -0.04, 0.0, 74, 0.07), (dip("#fff3c4", 0.085, "#7cc04f"), 0.2, -0.13), (herbs(3, 0.09, 64), 0.2, 0.08))


def nam_chien_gion():
    one = lambda i: Clay().ball((0, 0.066, 0), (0.06, 0.044, 0.06), "#dd9b3a", 3, 0.10, i, gloss=0.35, spots=("#a8601a", 0.2)).ball((0, 0.024, 0), (0.03, 0.03, 0.03), "#efd9a8", 2, 0.06, i)
    return lay(Clay(), *around(5, 0.135, one, 0.3, 0.006), (one(8), 0.0, 0.03, 0, 0.05), (dip("#7a2f14", 0.075), 0.12, -0.2), (mushroom(0.055), -0.13, -0.2, 20))


def banh_goi():
    def pillow(i):
        a = np.linspace(0, math.pi, 15)
        pts = np.array([[(q * 0.125 * math.cos(t), 0.012 + 0.05 * math.sin(math.pi * min(1, q)) * (0.4 + 0.6 * math.sin(t)), q * 0.105 * math.sin(t)) for q in (0.0, 0.3, 0.6, 0.85, 1.0)] for t in a])
        c = Clay().grid(pts, "#e0a03c", 0.4).grid(pts * (1, 0.1, 1), "#a8651d", 0.2)
        return c.tube([(0.125 * math.cos(t), 0.014 + 0.006 * math.sin(14 * t), 0.105 * math.sin(t)) for t in np.linspace(0, math.pi, 29)], [0.011 + 0.004 * (k % 2) for k in range(29)], "#f0c066", 6, 0.35)
    return lay(leaf_mat(0.31), (pillow(0), -0.13, 0.04, 8, 0.006), (pillow(1), 0.12, 0.06, -10, 0.006), (pillow(2), -0.02, -0.12, 4, 0.006), (pillow(3), 0.0, 0.0, 30, 0.05), (dip("#d8661e", 0.075), 0.2, -0.14), (chilli(0.07), 0.14, -0.22, 10))


def nem_ran():
    def cutroll(i):
        c = Clay().tube([(0, 0, 0), (0, 0.1, 0)], 0.042, "#c9762a", 12, 0.35, cap=False)
        return c.lathe([(0.043, 0.098), (0.036, 0.104), (0.0, 0.102)], ["#f0c27a", "#8a4a2c"], 12).ball((0.012, 0.105, 0.006), (0.013, 0.006, 0.013), "#5a3a2a", 1).ball((-0.012, 0.105, -0.008), (0.012, 0.006, 0.014), "#ffc93c", 1)
    return lay(Clay(), (leaf_mat(0.3), 0, 0), *around(6, 0.1, cutroll, 0.2, 0.012), (cutroll(7), 0, 0, 0, 0.016), (dip("#d8661e", 0.08), 0.19, -0.19), (herbs(3, 0.1, 67), -0.18, -0.12, -60))


def cha_ca_hoi():
    one = lambda i: patty(0.09, 0.032, "#ea8a52", i, "#b8501d", 0.16)
    return lay(leaf_mat(0.31), *around(5, 0.145, one, 0.4, 0.006), (one(6), 0, 0, 0, 0.045), (herbs(4, 0.1, 68), 0, 0.01, 0, 0.102), (scallion(12, 0.2, 69), 0, 0, 0, 0.06))


def banh_ran():
    def sesame(i):
        c = Clay().ball((0, 0.068, 0), 0.07, "#d98f36", 3, 0.02, i, gloss=0.4)
        for k in range(34):
            y = 1 - 1.5 * (k + 0.5) / 34
            q, a = math.sqrt(1 - y * y), k * 2.4
            c.ball((0.069 * q * math.cos(a), 0.068 + 0.069 * y, 0.069 * q * math.sin(a)), (0.0075, 0.005, 0.0075), "#fff3d2", 0)
        return c
    half = Clay().lathe([(0, 0), (0.05, 0.012), (0.07, 0.055), (0.07, 0.066), (0.058, 0.066), (0.046, 0.067), (0, 0.072)], ["#d98f36", "#d98f36", "#c67a24", "#fff3da", "#7a3a1c", "#8f4a26"], 20, gloss=0.5)
    return lay(leaf_mat(0.31), *around(4, 0.13, sesame, 0.8, 0.006), (sesame(5), 0, 0.02, 0, 0.09), (half, 0.02, -0.21, 0, 0.004), (drizzle(0.09, "#f2a81e", 3, 0.006), 0.0, 0.02, 0, 0.16))


def khoai_lang_ken():
    c, rnd = Clay(), random.Random(3)
    for i, (x, _, z, yaw) in enumerate(scatter(20, 0.17, 7)):
        c.ball((x, 0.03 + 0.028 * (i % 4), z), (0.02, 0.018, 0.095), ("#f08a2c", "#8a4a9a", "#f5a04a")[i % 3], 2, 0.03, i, 0.5, yaw=yaw * 0.25 + 60 * (i % 2), pitch=rnd.uniform(-9, 9), spots=("#f3cf7a", 0.3))
    return lay(leaf_mat(0.31), (c, 0, 0.01, 0, 0.006), (drizzle(0.15, "#ffb52e", 4, 0.007), 0, 0, 20, 0.135))


def chips(n=26, r=0.1, seed=3):
    c = Clay()
    for i, (x, _, z, yaw) in enumerate(scatter(n, r, seed)):
        c.ball((x, 0.018 + 0.026 * (i % 4), z), (0.013, 0.013, 0.062), mix("#f4c23f", "#d98a35", 0.12 * (i % 4)), 1, box=0.8, yaw=yaw, pitch=9 * (i % 3 - 1))
    return c


def ga_khoai_chien():
    return lay(Clay(), (chips(), -0.13, 0.04), (chicken_bits(8, 0.1, "#dc8f36", 71), 0.1, 0.02, 0, 0.006), (drumstick("#cf7a22"), 0.08, -0.07, -30, 0.03, 1.25), (dip("#d8301c", 0.075), -0.07, -0.2), (herbs(3, 0.09, 71), 0.15, 0.17))


def fillet(i):
    return Clay().ball((0, 0.034, 0), (0.125, 0.036, 0.058), "#e2a03c", 3, 0.08, i, 0.75, spots=("#f58a5c", 0.3))


def ca_hoi_khoai():
    return lay(Clay(), (chips(30, 0.11, 5), -0.12, 0.06), (fillet(1), 0.08, -0.02, 30, 0.004), (fillet(2), 0.03, -0.13, 12, 0.012), (herbs(3, 0.08, 75), 0.2, 0.1), (dip("#fff3c4", 0.07, "#7cc04f"), 0.21, -0.17))


def ngo_chien_bo():
    return lay(Clay(), (corn_bits(80, 0.2, 72), 0, 0, 0, 0.012), (corn_bits(50, 0.14, 73), 0, 0, 0, 0.045), (corn_bits(20, 0.07, 75), 0, 0, 0, 0.075), (scallion(14, 0.15, 73), 0, 0, 0, 0.07), (shredded(8, 0.1, "#c98a3e", 74, 0.007, 0.05), 0, 0, 0, 0.07))


def banh_khoai_pho_mai():
    c = cake(0.22, 0.05, "#d99a38", "#eebb58")
    c = lay(wedge(c, 18), (cut(0.217, 0.05, ["#d99a38", "#ffe9a0", "#ffd23c"], 18), 0, 0))
    return lay(c, (melted(0.12, seed=4), -0.06, 0.07, 0, 0.05), (potato_bits(5, 0.1, 75, "#f6d77e", 0.024), -0.06, 0.07, 0, 0.058), (scallion(12, 0.12, 76), -0.06, 0.07, 0, 0.064), (cheese(0.09), 0.17, -0.2, -20))


def banh_ngo_pho_mai():
    one = lambda i: lay(patty(0.1, 0.028, "#e3a02c", i, "#a8601a", 0.12), (melted(0.066, seed=i), 0, 0, 0, 0.05), (corn_bits(9, 0.055, 77 + i), 0, 0, 0, 0.055))
    return lay(Clay(), (one(0), -0.12, 0.08, 0, 0.006), (one(1), 0.12, 0.09, 40, 0.006), (one(2), 0.0, -0.1, 80, 0.012), (cheese(0.15), 0.19, -0.15, -30), (herbs(3, 0.09, 78), -0.18, -0.12, -40))


# ---- from the pot
POTS = dict(iron=("#6a625a", "#3a3836"), indigo=("#e8b23a", "#2f3f7a"), clay=("#5a2f1c", "#a8572f"), red=("#2f3f7a", "#c8412f"), green=("#e8b23a", "#2f7a55"), wood=("#6b4423", "#b5803f"), pink=("#ffffff", "#c24a86"))
pot = lambda broth, kind, *parts: soup(broth, *parts, trim=POTS[kind][0], body=POTS[kind][1])  # the bowls' colours are those of the brocade
noodle_pot = lambda broth, kind, noodle, seed, *parts: pot(broth, kind, (noodles(0.2, 0.055, noodle, 9, seed), 0, 0.01), *parts)
thick_soup = lambda colour, kind, *parts: pot(colour, kind, (drizzle(0.2, mix(colour, "#ffffff", 0.6), 2, 0.006, seed=2), 0, 0, 20, -0.004), *parts)


def porridge(kind, *parts):
    return congee(*parts, body=POTS[kind][1])


def thang_co():
    return pot("#6b3216", "iron", (stew_bits(7, 0.14, "#5e2a1c", 81, 0.055), 0, 0.0, 0, -0.012), (stew_bits(4, 0.1, "#f7d566", 82, 0.045), 0.08, -0.09, 0, -0.01), (bok_choy(0.145), -0.105, 0.05, -40, 0), (chilli(0.08), 0.04, -0.16, 20, 0.008), (chilli(0.07), -0.13, -0.11, -40, 0.008), (scallion(9, 0.21, 83), 0, 0, 0, 0.012))


def lau_ca_hoi():
    return pot("#e8682c", "indigo", (salmon(0.19, 0.09), 0.04, -0.02, 24, 0.002), (salmon(0.17, 0.085), -0.05, -0.12, -10, 0.004), (bok_choy(0.145), -0.105, 0.04, -50, 0), (mushroom(0.058), 0.13, 0.09, 40, 0.002), (mushroom(0.055), 0.06, 0.15, 10, 0.002), (chilli(0.07), 0.15, -0.12, 30, 0.006), (scallion(8, 0.21, 84), 0, 0, 0, 0.01))


def lau_ga():
    return pot("#e2b040", "red", (drumstick("#e8c080"), 0.05, -0.03, 40, -0.014, 1.25), (mushroom(0.06), -0.13, -0.09, 20, 0.002), (mushroom(0.055), -0.05, -0.17, -10, 0.002), (bok_choy(0.15), -0.085, 0.06, -30, 0), (chicken_bits(4, 0.05, "#f0cf98", 85), 0.12, 0.12, 0, -0.01), (scallion(9, 0.21, 86), 0, 0, 0, 0.012))


def lau_nam():
    return pot("#c99a4a", "wood", (mushroom(0.068), -0.12, -0.06, 30, 0.002), (mushroom(0.064, "#e8d3ae"), -0.03, -0.14, 0, 0.004), (mushroom(0.06, "#8a5a3a"), -0.13, 0.07, 80, 0.002), (mushroom(0.058), 0.0, 0.0, 140, 0.008), (corn_cob(0.11, 0.045), 0.13, -0.06, 60, -0.012), (corn_cob(0.1, 0.045), 0.1, 0.08, -30, -0.012), (bok_choy(0.14), 0.0, 0.1, 10, 0.002))


def pho_tay_bac():
    return noodle_pot("#9a4a1c", "indigo", "#d9a084", 87, (meat_slices(5, "#6b2f1f", "#a8604a", 0.085, 0.048), 0.04, -0.05, 14, 0.045), (bok_choy(0.15), -0.12, 0.04, -40, 0.035), (chilli(0.07), 0.13, 0.09, -30, 0.03), (scallion(10, 0.2, 88), 0, 0, 0, 0.05))


def mi_ca_hoi():
    return noodle_pot("#e09a3c", "red", "#ffd75e", 89, (salmon(0.19, 0.09), 0.05, -0.05, 20, 0.046), (bok_choy(0.15), -0.12, 0.02, -30, 0.035), (scallion(9, 0.2, 90), 0, 0, 0, 0.05), (herbs(2, 0.09, 91), 0.06, 0.1, 0, 0.05))


def mi_ga_ngo():
    return noodle_pot("#efc552", "green", "#ffe89a", 92, (shredded(18, 0.09, "#fbe3bb", 93, 0.0125, 0.1), -0.08, -0.02, 0, 0.05), (corn_bits(28, 0.085, 94), 0.1, -0.05, 0, 0.045), (corn_cob(0.09, 0.04), 0.07, 0.11, 30, 0.01), (scallion(8, 0.2, 95), 0, 0, 0, 0.05))


def chao_thit_nam():
    return porridge("indigo", (stew_bits(8, 0.09, "#8a4530", 96, 0.026), -0.04, -0.03, 0, 0), (mushroom(0.058), 0.11, -0.07, 30, 0.004), (mushroom(0.054), 0.1, 0.07, -40, 0.004), (mushroom(0.05), -0.12, 0.08, 70, 0.004), (scallion(12, 0.2, 97), 0, 0, 0, 0.012), (herbs(3, 0.08, 98), 0.0, 0.03, 0, 0.03))


def chao_ca_hoi():
    return porridge("clay", (salmon(0.17, 0.085), 0.02, -0.04, 20, -0.004), (salmon(0.13, 0.075), -0.1, 0.07, -40, -0.004), (corn_bits(30, 0.21, 99), 0, 0, 0, 0), (scallion(10, 0.2, 100), 0, 0, 0, 0.012), (herbs(3, 0.08, 101), 0.09, 0.09, 30, 0.02))


def chao_ga_dau():
    return porridge("green", (shredded(20, 0.1, "#eec98d", 102, 0.014, 0.1), 0.0, 0.02, 0, 0.004), (beans(26, 0.2, 103), 0, 0, 0, 0), (scallion(9, 0.2, 104), 0, 0, 0, 0.014), (herbs(3, 0.08, 105), 0.0, 0.03, 0, 0.045))


def ham_ngo_khoai():
    return pot("#d98a30", "clay", (corn_cob(0.12, 0.048), -0.1, -0.08, 30, -0.012), (corn_cob(0.12, 0.048), 0.12, 0.06, -50, -0.012), (corn_cob(0.11, 0.045), -0.05, 0.13, 80, -0.012), (stew_bits(5, 0.09, "#7c3a22", 106, 0.05), 0.06, -0.06, 0, -0.012), (stew_bits(4, 0.08, "#f7d566", 107, 0.044), 0.0, 0.03, 0, 0), (scallion(9, 0.2, 108), 0, 0, 0, 0.012))


def dau_ham():
    return pot("#b8401c", "wood", (beans(52, 0.23, 109, "#8a2c18", 0.02), 0, 0, 0, -0.006), (stew_bits(5, 0.12, "#6b2f1f", 110, 0.046), 0, 0.0, 0, -0.004), (stew_bits(4, 0.13, "#f7d566", 111, 0.042), 0.02, -0.02, 90, -0.002), (herbs(3, 0.09, 112), 0.0, 0.02, 0, 0.06))


def sup_khoai_sua():
    return thick_soup("#f7e6ae", "indigo", (stew_bits(6, 0.13, "#f2c95a", 113, 0.038), 0.0, 0.0, 0, -0.012), (mushroom(0.055), 0.12, -0.08, 30, 0.002), (mushroom(0.052), -0.12, -0.08, -20, 0.002), (mushroom(0.05), 0.0, 0.14, 100, 0.002), (scallion(11, 0.2, 114), 0, 0, 0, 0.008))


def sup_ngo_sua():
    return thick_soup("#fbe08a", "red", (corn_bits(46, 0.22, 115), 0, 0, 0, -0.004), (shredded(14, 0.08, "#fff0d2", 116, 0.013, 0.09), 0.0, 0.01, 0, 0.004), (herbs(3, 0.09, 117), 0.0, 0.0, 0, 0.04))


def che_dau():
    c = pot("#6e2418", "pink", (beans(60, 0.23, 118, "#7a2418", 0.02), 0, 0, 0, -0.008))
    return lay(c, (drizzle(0.19, "#fffaf0", 3, 0.010, seed=4), 0, 0, 30, SOUP_Y + 0.018), (herbs(2, 0.07, 119), 0.02, 0.0, 0, SOUP_Y + 0.03))


def che_ngo_dau():
    return pot("#fff3d6", "green", (corn_bits(34, 0.21, 120), 0, 0, 0, -0.002), (beans(26, 0.2, 121, "#8a2c1c", 0.019), 0, 0, 40, -0.002), (scatter_beads("#ffffff", 14, 0.21, 6), 0, 0))


# ---- from the coals
def on_sticks(*kinds, n=3, bed=True):
    """n skewers side by side; kinds: what is on each, from left to right, twice."""
    def one(k):
        c = Clay().put(stick(0.58), (0.03, 0.05, 0))
        x, row = -0.205, [*kinds, *kinds]
        for i, name in enumerate(row):
            m = DONE[name]()
            lo, hi = m.bounds()
            long = max(0.07, float(hi[2] - lo[2]) * 0.62)
            c.put(m, (x + long / 2, 0.05, 0), yaw=90, roll=20 * i + 60 * k, scale=0.62)
            x += long
        return c
    return lay(leaf_mat(0.33) if bed else Clay(), *[(one(i), 0.0, (i - (n - 1) / 2) * 0.115, 5 * (-1) ** i, 0.006) for i in range(n)])


DONE = dict(  # on the skewer when it is done, round the z axis, 0.15 long or more
    Meat=lambda: chunk((0.075, 0.075, 0.072), "#7c3a22", 1), Chicken=lambda: chunk((0.072, 0.07, 0.072), "#dc9a44", 2, "#8a4a18"), Mushroom=lambda: cap("#a8714a", "#ecd2a4"),
    Sausage=lambda: link("#a8402a"), Onion=lambda: wedge_of_onion("#f0cf9a", "#b8804a"), Corn=lambda: cob(0.22, 0.066, "#f7bf2e", "#a8641a"), Potato=lambda: chunk((0.078, 0.074, 0.074), "#e2a840", 4, "#8a5a1c"),
    Egg=lambda: shell("#edc48e", "#a86a34"))
FRESH = dict(  # and before
    Meat=lambda: chunk((0.075, 0.075, 0.072), "#c4474a", 1, None), Chicken=lambda: chunk((0.072, 0.07, 0.072), "#f2c9b4", 2, None), Mushroom=lambda: cap("#d9c0a0", "#fbf0dc"),
    Sausage=lambda: link("#d9786a", None), Onion=lambda: wedge_of_onion("#fbf3ff", "#c79ad0"), Corn=lambda: cob(0.22, 0.066), Potato=lambda: chunk((0.078, 0.074, 0.074), "#f8e2a0", 4, None), Egg=lambda: shell("#fdf6ea", None))


def cap(skin, flesh):
    return Clay().ball((0, 0.012, 0), (0.078, 0.058, 0.072), skin, 2, 0.03, 1, gloss=0.4).ball((0, -0.03, 0), (0.05, 0.045, 0.05), flesh, 2, 0.02, 2)


def link(colour, mark="#4a1c10"):
    z = np.linspace(-1, 1, 9)
    c = Clay().tube([(0, 0, 0.1 * k) for k in z], [0.058 * math.sqrt(max(0.05, 1 - abs(k) ** 6)) for k in z], colour, 10, 0.6)
    for k in (-0.5, 0, 0.5) if mark else ():
        for s in (-1, 1):
            c.ball((0, s * 0.054, 0.1 * k), (0.04, 0.007, 0.009), mark, 1, yaw=25)
    return c


def wedge_of_onion(colour, edge):
    c = Clay()
    for i in range(4):
        c.ball((0, 0, 0.036 * (i - 1.5)), (0.078 - 0.006 * (i % 2), 0.066, 0.017), colour if i % 2 else mix(colour, edge, 0.55), 2, 0.03, i, gloss=0.4)
    return c


def shell(colour, spot):
    return Clay().ball((0, 0, 0), (0.078, 0.078, 0.1), colour, 3, 0, 0, gloss=0.3, spots=(spot, 0.18) if spot else None)


def thit_xien():
    return on_sticks("Meat", "Meat", "Onion")


def ga_xien():
    return on_sticks("Chicken", "Onion", "Chicken")


def xuc_xich_xien():
    return on_sticks("Sausage", "Corn")


def nam_xien():
    return on_sticks("Mushroom", "Onion", "Corn", bed=False)


def xien_thap_cam():
    return on_sticks("Meat", "Mushroom", "Sausage")


def ga_ngo_xien():
    return on_sticks("Chicken", "Corn", "Mushroom")


def ngo_nuong():
    one = lambda i: Clay().put(cob(0.34, 0.058, "#f7b92c", "#8a4a14"), (0, 0.058, 0), yaw=90).put(stick(0.2, 0.011), (0.25, 0.058, 0))
    husk = Clay().leaf((0, 0, 0), 0.3, 0.12, "#b9c56a", "#e6e0a0", yaw=-78, curl=0.12).leaf((0, 0, 0), 0.28, 0.11, "#a3b552", "#e6e0a0", yaw=-105, curl=0.15)
    return lay(leaf_mat(0.32), *[(husk, 0.12, 0.13 - 0.13 * i, 0, 0.004) for i in range(3)], *[(one(i), -0.03, 0.13 - 0.13 * i, 5 * (-1) ** i, 0.012) for i in range(3)], (scallion(16, 0.2, 122), -0.03, 0, 0, 0.115))


def khoai_nuong():
    whole = lambda i: Clay().ball((0, 0.056, 0), (0.165, 0.056, 0.066), "#7a3a4a", 3, 0.07, i, gloss=0.2, spots=("#4a2028", 0.25))
    split = Clay().ball((0, 0.05, 0), (0.17, 0.052, 0.075), "#7a3a4a", 3, 0.05, 5, spots=("#4a2028", 0.25)).ball((0, 0.074, 0), (0.15, 0.036, 0.054), "#f7922c", 3, 0.08, 6, gloss=0.5, spots=("#ffc05a", 0.3))
    return lay(leaf_mat(0.32), (whole(1), -0.02, 0.15, 8, 0.004), (whole(2), 0.03, 0.03, -6, 0.004), (split, 0.0, -0.12, 5, 0.01))


def trung_nuong():
    one = lambda i: lay(Clay().put(stick(0.6, 0.007), (0.03, 0.062, 0)), *[(Clay().put(shell("#f0cb98", "#a86a34"), scale=0.8), -0.17 + 0.165 * k, 0, 90, 0.062) for k in range(3)])
    return lay(leaf_mat(0.33), *[(one(i), 0, (i - 1) * 0.145, 4 * (-1) ** i, 0.006) for i in range(3)], (dip("#d8d0c0", 0.06, "#5a4a3a"), 0.24, -0.22))


# ---- sticky rice
def sticky(colour, r=0.17, h=0.1, seed=6, grains=80, **kw):
    return rice(r, h, colour, seed, grains, **kw)


def xoi_ngu_sac():
    colours = "#d8324a", "#ffc21c", "#5fa83c", "#7a3aa0", "#fffaf0"
    return lay(leaf_mat(0.33), *around(5, 0.145, lambda i: sticky(colours[i], 0.095, 0.085, 6 + i, 34), 0.0, 0.004), (corn_bits(40, 0.085, 12), 0, 0, 0, 0.055), (beans(8, 0.2, 123, "#8a2c1c", 0.014), 0, 0, 0, 0.055))


def banh_chung():
    def parcel():
        c = Clay().ball((0, 0.055, 0), (0.125, 0.056, 0.125), "#3f7f36", 3, 0.0, 0, 0.3, gloss=0.35)
        for k in (-0.045, 0.045):
            for turn in (0, 90):
                c.put(Clay().tube([(-0.127, 0.012, k), (-0.124, 0.108, k), (0.124, 0.108, k), (0.127, 0.012, k)], 0.005, "#f0dc9a", 5), yaw=turn)
        return c
    open_ = Clay().ball((0, 0.045, 0), (0.125, 0.045, 0.125), "#cfe0a0", 3, 0.01, 1, 0.3).ball((0, 0.075, 0), (0.1, 0.018, 0.1), "#f3e2a0", 2, 0.02, 2, 0.35)
    open_ = lay(open_, (stew_bits(5, 0.06, "#a86a4a", 124, 0.022), 0, 0, 0, 0.082), (beans(12, 0.085, 125, "#d8a83c", 0.013), 0, 0, 0, 0.09))
    return lay(leaf_mat(0.33), (parcel(), -0.1, 0.1, 12, 0.006), (open_, 0.1, -0.09, -10, 0.006))


def com_lam():
    return lay(leaf_mat(0.33), (bamboo(0.46, 0.05), -0.02, 0.13, 6, 0.006), (bamboo(0.46, 0.05, "#6f8a3c"), 0.0, 0.01, -5, 0.006), (sticky("#fffdf0", 0.075, 0.06, 7, 30), 0.13, -0.15, 0, 0.006), (sticky("#fffdf0", 0.075, 0.06, 8, 30), 0.02, -0.16, 0, 0.006),
               (beans(12, 0.15, 126, "#6b2418", 0.014), 0.06, -0.16, 0, 0.055), (dip("#b8925a", 0.06, "#5a3a1c"), -0.15, -0.16))


def xoi_ga_ban():
    return lay(leaf_mat(0.33), (sticky("#ffd86a", 0.18, 0.1), -0.06, 0.05, 0, 0.004), (drumstick("#c9742a"), 0.08, -0.07, 40, 0.02, 1.45), (chicken_bits(5, 0.06, "#c9742a", 127), -0.07, 0.03, 0, 0.09), *[(mushroom(0.06), x, z, a, 0.008) for x, z, a in ((-0.2, -0.17, 30), (-0.07, -0.21, -20), (0.21, 0.13, 15))], (scallion(8, 0.12, 128), -0.06, 0.04, 0, 0.09))


def men_men():
    c = soup("#f5cf5a", trim="#6b4423", body="#a8713a")
    c.ball((0, SOUP_Y, 0), (0.25, 0.085, 0.25), "#f7cb4a", 3, 0.06, 7, gloss=0.1, spots=("#ffe79a", 0.4))
    return lay(c, (corn_bits(34, 0.2, 129), 0, 0, 0, SOUP_Y + 0.045), (beans(14, 0.17, 130, "#8a2c1c", 0.016), 0, 0, 0, SOUP_Y + 0.055))


def xoi_thit_nuong():
    return lay(leaf_mat(0.33), (sticky("#fffaf0", 0.165, 0.1), -0.08, 0.08, 0, 0.004), (meat_slices(6, "#7c3a22", grill=True, size=0.095, spread=0.05), 0.07, -0.08, 24, 0.008), (onion_rings(5, 0.036, 131, spread=0.06), 0.13, 0.1, 0, 0.008), (scallion(8, 0.09, 132), -0.08, 0.08, 0, 0.1))


def xoi_ga_nuong():
    return lay(leaf_mat(0.33), (sticky("#8a4ab0", 0.165, 0.1), -0.08, 0.08, 0, 0.004), (chicken_bits(8, 0.1, "#cf8430", 133), 0.09, -0.06, 0, 0.008), (drumstick("#c9742a"), 0.08, -0.1, 60, 0.03, 1.2), (onion_rings(5, 0.036, 134, spread=0.06), 0.13, 0.11, 0, 0.008), (scallion(8, 0.09, 135), -0.08, 0.08, 0, 0.1))


PIECES.update({  # what lies on a plate until the dish is whole, and in the pan before it is done
    "fry(Salmon)": lambda: lay(Clay(), (fillet(1), 0.0, 0.055, 8), (fillet(2), 0.0, -0.06, -6)),
    "pan(Salmon)": lambda: salmon(0.28, 0.13), "raw(Salmon)": lambda: salmon(0.28, 0.13, "#ff8a6a", "#ffe6da"), "pan(Bacon)": rashers,
    "raw(Bacon)": lambda: lay(Clay(), *[(bacon(0.26, 0.062, "#e2807e", "#fdf0e6", i), 0, (i - 1) * 0.062) for i in range(3)]), "pan(Sausage)": links,
    "raw(Sausage)": lambda: lay(Clay(), *[(sausage(0.22, 0.034, "#dd8a7c", 0), 0, (i - 1) * 0.078) for i in range(3)]),
    **{f"grill({f})": lambda f=f: lay(Clay(), *around(4, 0.085, lambda i: Clay().put(DONE[f](), (0, 0.06, 0), scale=0.85), 0.5)) for f in ("Meat", "Chicken")},
    "Apple": lambda: apple_slices(5, 0.075, 0.045), "Peach": lambda: lay(Clay(), *[(peach(0.09, 0.022), 0.01 * i, 0.06 * (1 - i), 6 * i) for i in range(3)]),
    "Grapes": lambda: grapes(12, 0.028, length=0.17), "Blackberry": lambda: lay(Clay(), *around(3, 0.06, lambda i: blackberry(0.045), 0.5)),
})
