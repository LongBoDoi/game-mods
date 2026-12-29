"""What each of our own dishes looks like, put together from lvgen.dishes.food. x is right, z is away from the chef."""
from lvgen.dishes import food
from lvgen.clay import TAU, Clay, mix
from lvgen.dishes.food import *  # noqa: F401,F403  the parts


def lay(c, *parts, y=0.0):
    """parts: (model, x, z[, yaw[, height[, scale]]])"""
    for m, x, z, *more in parts:
        yaw, up, scale = (list(more) + [0, 0, 1][len(more):])[:3]
        c.put(m, (x, y + up, z), yaw=yaw, scale=scale)
    return c


def soup(broth, *parts, trim="#2f6fb0", body="#f6f3ec"):
    return lay(bowl(broth, trim, body), *parts, y=SOUP_Y)


def noodle_soup(broth, *parts, noodle="#fdf4dc", seed=1, trim="#2f6fb0"):
    return soup(broth, (noodles(0.2, 0.055, noodle, 9, seed), 0, 0.01), *parts, trim=trim)


# ---- noodle soups
def pho_bo():
    return noodle_soup("#c07a2c", (meat_slices(4, "#a8553d", "#dd9a80", 0.085, 0.052), 0.02, -0.03, 8, 0.045), (onion_rings(4, 0.034, 2, spread=0.05), -0.13, 0.05, 0, 0.045),
                       (herbs(3, 0.10), 0.0, 0.055, 0, 0.055), (scallion(9, 0.2, 1), 0, 0, 0, 0.05), (chilli(), 0.13, -0.13, 30, 0.02))


def pho_ga():
    return noodle_soup("#e2b64c", (shredded(20, 0.1, "#f6dfb6", 3, 0.0125, 0.1), 0.03, -0.03, 0, 0.05), (herbs(3, 0.10, 2), -0.10, 0.06, -50, 0.05),
                       (scallion(10, 0.2, 2), 0, 0, 0, 0.05), (onion_rings(3, 0.03, 5, spread=0.03), 0.13, 0.09, 0, 0.04), seed=4, trim="#d8402f")


def hu_tieu():
    return noodle_soup("#dfa957", (prawns(3, 0.075, size=1.15), 0.09, -0.05, 20, 0.045), (meat_slices(3, "#d69a7c", "#f3d3bf", 0.075, 0.046), -0.10, -0.04, 65, 0.045),
                       (scallion(9, 0.2, 4), 0, 0, 0, 0.05), (herbs(2, 0.09, 3), -0.02, 0.09, 0, 0.05), seed=6, trim="#2f8a5b")


def bun_ca():
    return noodle_soup("#e58a35", (fish_fillet("#e8a13f", 0.095, 0.052), 0.06, -0.06, 25, 0.045), (tomato(0.055), -0.11, -0.06, 0, 0.055), (tomato(0.05), -0.13, 0.05, 40, 0.05),
                       (herbs(3, 0.09, 4, "#7cc04f"), 0.04, 0.07, 20, 0.05), (scallion(6, 0.19, 6), 0, 0, 0, 0.05), seed=8)


def bun_rieu():
    return noodle_soup("#d9481f", (tomato(0.06), 0.10, -0.07, 0, 0.055), (tomato(0.055), 0.13, 0.05, 40, 0.05), (prawns(3, 0.07, size=1.05), -0.07, -0.05, 60, 0.045),
                       (herbs(3, 0.09, 5), 0.0, 0.08, 0, 0.05), (scallion(8, 0.2, 7), 0, 0, 0, 0.05), seed=9, trim="#e0a021")


def mi_trung():
    return noodle_soup("#d99a3a", (boiled_egg(0.068), 0.10, -0.06, 20, 0.04), (boiled_egg(0.068), 0.0, -0.12, -15, 0.035), (bok_choy(0.15), -0.12, -0.04, -20, 0.03),
                       (scallion(7, 0.18, 8), 0, 0, 0, 0.05), noodle="#ffd75e", seed=10, trim="#d8402f")


def bun_nam():
    return noodle_soup("#b98235", (mushroom(0.058), 0.03, -0.10, 10, 0.05), (mushroom(0.055), 0.13, -0.03, -40, 0.045), (mushroom(0.05), -0.05, -0.03, 60, 0.055),
                       (bok_choy(0.15), -0.11, 0.0, -45, 0.03), (scallion(6, 0.18, 9), 0, 0, 0, 0.05), seed=11, trim="#2f8a5b")


# ---- congee
def congee(*parts, body="#8a4b2c"):                         # white on white says nothing: congee comes in an earthen pot
    c = soup("#f1e2bf", *parts, trim="#6f3a20", body=body)
    for x, _, z, yaw in scatter(26, 0.25, 5):
        c.ball((x, SOUP_Y + 0.003, z), (0.011, 0.007, 0.021), "#fffdf3", 0, yaw=yaw)
    return c


def chao_ga():
    return congee((shredded(18, 0.10, "#eec98d", 6, 0.014, 0.1), 0, 0, 0, 0.004), (scallion(12, 0.2, 3), 0, 0, 0, 0.012), (carrot(), 0.12, -0.09, 0, 0.006), (carrot(0.034), -0.14, -0.06, 0, 0.006), (carrot(0.034), 0.06, 0.13, 0, 0.006), (herbs(3, 0.08, 6), -0.01, 0.05, 0, 0.04))


def chao_ca():
    return congee((fish_fillet("#f4e3c4", 0.085, 0.05, 2), 0.05, -0.05, 20, 0), (fish_fillet("#f4e3c4", 0.07, 0.045, 3), -0.09, 0.02, -50, 0), (carrot(), 0.11, 0.06, 0, 0.006), (carrot(), -0.03, 0.11, 0, 0.006),
                  (carrot(0.032), -0.12, -0.1, 0, 0.006), (herbs(3, 0.08, 7), 0.0, 0.03, 0, 0.05), (scallion(8, 0.21, 5), 0, 0, 0, 0.008), body="#5a6b7c")


# ---- soups and stews
def canh_chua():
    return soup("#e2963a", (fish_fillet("#f6e2c0", 0.10, 0.055, 4), 0.02, 0.0, -20, 0), (tomato(0.06), -0.13, -0.05, 0, 0.004), (tomato(0.055), 0.14, 0.09, 30, 0.002), (pineapple_bits(4, 0.06, 2), 0.11, -0.11, 0, 0.004),
                (pineapple_bits(3, 0.05, 4), -0.10, 0.11, 0, 0.004), (herbs(3, 0.09, 8), 0.03, 0.05, 0, 0.05), (scallion(8, 0.22, 8), 0, 0, 0, 0.004), trim="#e0a021")


def canh_cai():
    return soup("#d9c36a", (bok_choy(0.18), -0.06, -0.09, -20, 0), (bok_choy(0.16), 0.03, 0.02, 60, 0), (meat_slices(3, "#c88a6d", "#efc9b2", 0.075, 0.048), 0.10, -0.08, 30, 0.0), (scallion(7, 0.22, 2), 0, 0, 0, 0.004), trim="#2f8a5b")


def stew_bits(n, r, colour, seed, size=0.045):
    return potato_bits(n, r, seed, colour, size)


def bo_kho():
    return soup("#a5371a", (stew_bits(6, 0.13, "#7c3a22", 3, 0.052), 0.0, -0.01, 0, -0.015), (carrot(0.045, 0.03), 0.13, -0.07, 0, 0.004), (carrot(0.045, 0.03), -0.12, 0.07, 0, 0.004), (carrot(0.04, 0.03), -0.05, -0.16, 0, 0.004),
                (onion_rings(3, 0.036, 6, spread=0.05), 0.06, 0.12, 0, 0.012), (herbs(3, 0.10, 9), 0.0, 0.0, 0, 0.07), trim="#e0a021")


def ca_ri_ga():
    return soup("#e79a17", (drumstick("#c9782a"), 0.07, -0.02, 35, -0.015, 1.25), (stew_bits(4, 0.09, "#f7d566", 8, 0.045), -0.11, 0.03, 0, -0.012), (carrot(0.042, 0.03), -0.02, -0.16, 0, 0.004), (carrot(0.042, 0.03), 0.10, 0.13, 0, 0.004),
                (herbs(3, 0.09, 10), -0.05, 0.06, -20, 0.045), (chilli(), -0.15, -0.09, -40, 0.006), trim="#d8402f")


def sup_bap():
    c = soup("#f1c95a", (corn_bits(34, 0.21, 2), 0, 0, 0, -0.004), (shredded(9, 0.07, "#fbe9c6", 9, 0.012, 0.09), 0.02, 0.0, 0, 0.008), (scallion(10, 0.2, 10), 0, 0, 0, 0.01), trim="#2f8a5b")
    for x, _, z, yaw in scatter(9, 0.2, 9):
        c.ball((x, SOUP_Y + 0.006, z), (0.05, 0.006, 0.018), "#fff6dc", 1, 0.1, 3, yaw=yaw)
    return c


# ---- rice plates
def rice_plate(*parts, tint="#fffdf6", at=(-0.12, 0.07)):
    return lay(Clay(), (rice(0.155, 0.12, tint, 2, 80), *at), *parts)


def com_tam():
    return rice_plate((meat_slices(5, "#a04a26", grill=True, size=0.10, spread=0.055), 0.11, -0.04, 25), (cucumber(0.052), -0.20, -0.13, 0, 0), (cucumber(0.052), -0.13, -0.17, 0, 0.008), (cucumber(0.052), -0.05, -0.19, 0, 0.004),
                      (scallion(8, 0.09, 11), -0.12, 0.07, 0, 0.115), (herbs(2, 0.09, 11), 0.05, 0.16, 20))


def com_trung():
    return rice_plate((fried_egg(0.13), 0.10, -0.05, 0, 0.012), (tomato(0.056), -0.17, -0.13, 0, 0), (tomato(0.056), -0.08, -0.17, 40, 0.008), (scallion(8, 0.08, 12), -0.12, 0.07, 0, 0.115), (tomato(0.05), 0.09, 0.17, 0, 0))


def com_ga():
    return rice_plate((drumstick("#cf7f2c"), 0.10, -0.03, 40, 0, 1.45), (cucumber(0.052), -0.18, -0.13, 0, 0), (cucumber(0.052), -0.10, -0.17, 0, 0.008), (herbs(3, 0.10, 12), 0.09, 0.15, 30), tint="#ffe9a3")


def com_ca():
    return rice_plate((fish("#dc8f36", 0.42), 0.05, -0.12, 8), (tomato(0.052), 0.13, 0.08, 0, 0), (tomato(0.052), 0.20, 0.03, 30, 0.008), (scallion(8, 0.08, 13), -0.10, 0.09, 0, 0.115), at=(-0.10, 0.09))


def com_tom():
    return rice_plate((prawns(4, 0.085, size=1.15), 0.11, -0.05, 10), (carrot(0.045), -0.19, -0.12, 0, 0), (carrot(0.045), -0.12, -0.17, 0, 0.008), (carrot(0.042), -0.04, -0.19, 0, 0.002), (herbs(3, 0.09, 13), 0.09, 0.14, 30), (scallion(8, 0.08, 14), -0.12, 0.07, 0, 0.115))


def com_dac_biet():
    return rice_plate((meat_slices(4, "#a04a26", grill=True, size=0.095, spread=0.052), 0.12, 0.06, 65), (fried_egg(0.12), 0.05, -0.12, 0, 0.012), (cucumber(0.05), -0.20, -0.12, 0, 0), (cucumber(0.05), -0.14, -0.17, 0, 0.008), (scallion(7, 0.08, 15), -0.12, 0.08, 0, 0.115))


# ---- noodle plates
def cold_noodles(*parts, seed=12, leaves=True):
    return lay(lay(Clay(), (lettuce(5, 0.17, seed, spread=300), 0.0, 0.02)) if leaves else Clay(), (noodles(0.15, 0.08, "#fffaf0", 9, seed), -0.09, 0.06, 0, 0.01), *parts)


def bun_cha():
    return cold_noodles((meat_slices(5, "#9a4524", grill=True, size=0.085, spread=0.05), 0.12, -0.02, 50), (dip("#d8661e", 0.085), -0.12, -0.17), (chilli(0.08), 0.02, -0.18, 15), *[(cucumber(0.046), x, z, 0, y) for x, z, y in ((-0.22, -0.04, 0), (0.12, 0.15, 0), (0.18, 0.10, 0.008))], (herbs(3, 0.09, 14), -0.07, 0.09, 0, 0.09), leaves=False)


def bun_tom():
    return cold_noodles((prawns(4, 0.085, size=1.15), 0.11, -0.06, 10, 0.012), (dip("#c8431f", 0.08), -0.14, -0.16), (shredded(16, 0.08, "#ff9430", 5, 0.0085, 0.09), 0.10, 0.12, 0, 0.012), (herbs(3, 0.09, 15), -0.07, 0.09, 0, 0.09), (chilli(0.08), 0.0, -0.2, 10), seed=14, leaves=False)


def bun_ga():
    return cold_noodles((chicken_bits(7, 0.10, "#dc8f36", 5), 0.11, -0.05, 0, 0.012), (cucumber(0.046), -0.20, -0.08, 0, 0), (cucumber(0.046), -0.15, -0.14, 0, 0.008), (cucumber(0.046), -0.07, -0.18, 0, 0.004), (herbs(3, 0.09, 16), -0.07, 0.09, 0, 0.09), (herbs(3, 0.11, 27), 0.13, 0.10, 30), seed=16, leaves=False)


def mi_xao():
    return lay(Clay(), (noodles(0.24, 0.11, "#e9b04a", 14, 17, 0.0135), 0, 0), (meat_slices(3, "#7c3a22", "#a9573c", 0.075, 0.048), 0.05, -0.07, 20, 0.07), (bok_choy(0.15), -0.12, -0.04, -30, 0.055), (bok_choy(0.14), 0.05, 0.06, 40, 0.085),
               (scallion(8, 0.2, 16), 0, 0, 0, 0.09))


# ---- banh mi
def filled(*parts):
    c = lay(Clay(), (baguette(), 0, -0.02), *parts, y=0.0)
    return c.put(baguette_lid(), (0.0, 0.118, 0.092), pitch=34)


def banh_mi():
    return Clay().put(baguette(0.46), (0.0, 0.0, 0.07), yaw=8).put(baguette_lid(0.46), (0.0, 0.055, 0.07), yaw=8).put(baguette(0.46), (0.0, 0.0, -0.10), yaw=-6).put(baguette_lid(0.46), (0.0, 0.055, -0.10), yaw=-6)


def banh_mi_thit():
    return filled((meat_slices(7, "#a8553d", "#dd9a80", 0.075, 0.056), 0, -0.02, 0, 0.07), *[(carrot(0.040), -0.19 + 0.095 * i, -0.075, 0, 0.085) for i in range(5)], (herbs(3, 0.08, 17), 0.06, -0.05, 180, 0.12))


def banh_mi_trung():
    return filled((fried_egg(0.10, 1), -0.11, -0.055, 0, 0.09), (fried_egg(0.10, 4), 0.10, -0.055, 0, 0.09), (carrot(0.042), -0.215, -0.06, 0, 0.083), (carrot(0.042), 0.0, -0.09, 0, 0.083), (carrot(0.042), 0.205, -0.07, 0, 0.083))


def banh_mi_ga():
    return filled((chicken_bits(8, 0.075, "#dc8f36", 7), -0.10, -0.03, 0, 0.07), (chicken_bits(8, 0.075, "#dc8f36", 8), 0.10, -0.03, 0, 0.07), (shredded(16, 0.085, "#ff9430", 10, 0.0085, 0.09), -0.10, -0.075, 0, 0.09), (shredded(16, 0.085, "#ff9430", 11, 0.0085, 0.09), 0.10, -0.075, 0, 0.09))


def banh_mi_ca():
    return filled((fish_fillet("#e8a13f", 0.115, 0.055, 5), -0.10, -0.04, 4, 0.075), (fish_fillet("#e8a13f", 0.115, 0.055, 6), 0.12, -0.04, -4, 0.075), *[(carrot(0.040), -0.19 + 0.095 * i, -0.095, 0, 0.09) for i in range(5)])


def banh_mi_tom():
    return filled(*[(carrot(0.042), -0.20 + 0.10 * i, -0.05, 0, 0.078) for i in range(5)], *[(prawn(size=1.0, colour="#e39a3c"), -0.165 + 0.11 * i, -0.07, 60, 0.097) for i in range(4)])


def banh_mi_nam():
    return filled(*[(mushroom(0.05), -0.18 + 0.09 * i, -0.06, 170 + 9 * i, 0.09) for i in range(5)], (shredded(12, 0.08, "#ff9430", 12, 0.0085, 0.09), -0.10, -0.045, 0, 0.075), (shredded(12, 0.08, "#ff9430", 13, 0.0085, 0.09), 0.10, -0.045, 0, 0.075), (herbs(3, 0.08, 18), 0.0, -0.05, 180, 0.12))


# ---- rolls
def rolls(make, sauce, extra=()):
    return lay(Clay(), (make(0), -0.02, 0.10, 4), (make(1), 0.01, 0.0, -3), (make(2), -0.05, -0.10, 5), (dip(sauce, 0.085), 0.20, -0.12), *extra)


def goi_cuon_tom():
    return rolls(lambda i: roll(0.30, 0.046, "#eef3e4", ("#c4e88c", "#fff6e0", "#e8683a", "#fff6e0"), [(-0.26, "#e8683a", 0.10), (0.02, "#f0824c", 0.10), (0.28, "#e8683a", 0.10)], seed=i), "#c8621f", [(cucumber(0.045), 0.20, 0.06, 0, 0), (cucumber(0.042), 0.14, 0.11, 0, 0.006)])


def goi_cuon_thit():
    return rolls(lambda i: roll(0.30, 0.046, "#eef3e4", ("#ff9430", "#7c3a22", "#fff6e0"), [(-0.22, "#9a4524", 0.15), (0.17, "#9a4524", 0.15)], seed=i), "#8a4a1c", [(carrot(0.045), 0.20, 0.06, 0, 0), (carrot(0.04), 0.14, 0.10, 0, 0.006)])


def goi_cuon_trung():
    return rolls(lambda i: roll(0.30, 0.046, "#f1f5e6", ("#c4e88c", "#ff9430", "#ffc93c", "#fff6e0"), [(-0.24, "#9ccf6a", 0.13), (0.03, "#ffc93c", 0.13), (0.28, "#ff9a3c", 0.10)], seed=i), "#c8431f", [(cucumber(0.045), 0.20, 0.06, 0, 0), (carrot(0.04), 0.14, 0.12, 0, 0.012)])


def cha_gio():
    fried = lambda i: roll(0.21, 0.036, "#d98a2f", ("#7a3b14", "#ff9430", "#fff0c8"), bump=0.05, seed=i)
    return lay(Clay(), (lettuce(5, 0.19, 9, spread=290), -0.03, 0.03), (fried(0), -0.12, -0.03, 30, 0.012), (fried(1), -0.03, 0.03, 26, 0.012), (fried(2), 0.05, 0.09, 30, 0.012), (fried(3), -0.05, 0.0, 78, 0.075), (dip("#d8661e", 0.085), 0.15, -0.14))


def banh_trang_nuong():
    c = Clay().lathe([(0, 0.0), (0.27, 0.0), (0.285, 0.012), (0.275, 0.018), (0, 0.016)], ["#d9a55c", "#e8bd77", "#c98a3e", "#f3cf8a"], 26, gloss=0.2, wobble=lambda a, q, y: (q * (1 + 0.03 * math.sin(7 * a)), y + 0.012 * (q > 0.2) * math.sin(5 * a)))
    c.lathe([(0.225, 0.018), (0.20, 0.026), (0, 0.027)], ["#f7b92c", "#ffd04a"], 24, gloss=0.6, wobble=lambda a, q, y: (q * (1 + 0.08 * math.sin(4 * a + 1)), y))
    return lay(c, (scallion(22, 0.2, 17), 0, 0, 0, 0.026), *[(mushroom(0.045), 0.15 * math.sin(a), 0.15 * math.cos(a), a * 57, 0.027) for a in (0.3, 1.6, 2.8, 4.1, 5.3)], (drizzle(0.17, "#d8301c", 4, 0.006), 0, 0, 25, 0.03))


# ---- steamed
def banh_bao():
    c = lay(basket(), (bun(0.115), -0.12, 0.08, 0, 0.034), (bun(0.115), 0.13, 0.07, 30, 0.034), (bun(0.115), 0.0, -0.13, 60, 0.034))
    return lay(c, (boiled_egg(0.042), 0.0, -0.145, 0, 0.128), (scallion(4, 0.03, 18), -0.12, 0.08, 0, 0.142), (scallion(4, 0.03, 19), 0.13, 0.07, 0, 0.142))


def xoi_ga():
    return lay(leaf_mat(), (rice(0.18, 0.10, "#fff1b8", 6, 90), -0.03, 0.03), (chicken_bits(6, 0.075, "#c9742a", 9), -0.02, 0.0, 0, 0.09), (scallion(9, 0.14, 20), -0.03, 0.0, 0, 0.07), (chilli(0.08), 0.17, -0.12, 30))


def xoi_bap():
    return lay(leaf_mat(), (rice(0.19, 0.11, "#fffdf2", 7, 70, [("#ffd23c", 46)]), 0, 0.02), (corn_bits(18, 0.22, 4), 0, -0.02), (shredded(8, 0.05, "#c98a3e", 14, 0.007, 0.05), 0, 0.02, 0, 0.105))


def ca_hap():
    return lay(leaf_mat(0.34), (fish("#b9c6cf", 0.5, "#eef2f0", False), 0.0, -0.02, 6, 0.006, 1.12), (onion_rings(4, 0.036, 9, spread=0.07), 0.0, -0.02, 0, 0.098), (scallion(9, 0.12, 21), 0.0, -0.03, 0, 0.09), (herbs(3, 0.10, 20), 0.03, 0.03, 0, 0.095))


def banh_flan():
    c = Clay().lathe([(0.19, 0.0), (0.185, 0.02), (0.15, 0.125), (0.14, 0.135), (0, 0.135)], ["#f8d67a", "#f9d983", "#8a3f12", "#9a4a16"], 26, gloss=0.9)
    c.lathe([(0.265, 0.0), (0.25, 0.01), (0, 0.011)], "#a9551b", 26, gloss=1.0, wobble=lambda a, q, y: (q * (1 + 0.06 * math.sin(3 * a)), y))
    return lay(c, (herbs(3, 0.08, 21), 0.0, -0.02, 0, 0.135))


# ---- from the pan and the fryer
def banh_xeo():
    c = Clay()
    a = np.linspace(0, math.pi, 17)
    for lift, tone in ((0.0, "#e2a11d"), (0.062, "#f7c22e")):                    # a crepe folded over its filling
        pts = np.array([[(q * 0.27 * math.cos(t), lift * (0.35 + 0.65 * math.sin(math.pi * min(1, q * 1.02))) + 0.012 * math.sin(7 * t) * q, q * 0.25 * math.sin(t) - 0.10) for q in (0.0, 0.3, 0.6, 0.85, 1.0)] for t in a])
        up = np.zeros_like(pts); up[..., 1] = 1
        c.grid(pts, tone, 0.45, normals=up)
        c.grid(pts - (0, 0.006, 0), mix(tone, "#a5661a", 0.35), 0.2, normals=-up)
    c = lay(c, *[(prawn(size=1.05), -0.14 + 0.095 * i, -0.115, 40 + 25 * i, 0.018) for i in range(4)], (shredded(10, 0.09, "#fffbe9", 15, 0.008, 0.08), 0.02, -0.10, 0, 0.02), (lettuce(4, 0.15, 10, spread=120), 0.17, -0.10, 130), (herbs(3, 0.09, 22), -0.2, -0.09, -60))
    return lay(c, *[(scallion(9, 0.10, 22), 0.0, 0.06, 0, 0.066)])


def trung_chien():
    c = Clay().lathe([(0.245, 0.0), (0.255, 0.018), (0.235, 0.034), (0, 0.038)], ["#d98f22", "#eeb02e", "#fbcb43"], 26, gloss=0.4, wobble=lambda a, q, y: (q * (1 + 0.05 * math.sin(4 * a) + 0.03 * math.sin(9 * a)), y))
    return lay(c, (stew_bits(12, 0.19, "#a9573c", 11, 0.021), 0, 0, 0, 0.022), (onion_rings(4, 0.03, 10, spread=0.14), 0, 0, 0, 0.036), (scallion(16, 0.2, 23), 0, 0, 0, 0.036), (herbs(3, 0.09, 23), 0.0, 0.0, 0, 0.04))


def bo_luc_lac():
    return lay(Clay(), (lettuce(6, 0.22, 11, spread=330), 0, 0.02), (stew_bits(9, 0.125, "#6f3019", 12, 0.05), 0.0, 0.0, 0, 0.01), (stew_bits(4, 0.06, "#8a4122", 13, 0.046), 0.0, 0.0, 0, 0.075), (scallion(8, 0.10, 24), 0, 0, 0, 0.115),
               *[(tomato(0.05), 0.21 * math.sin(k), -0.21 * math.cos(k), 0, 0.012) for k in (-0.9, -0.3, 0.3, 0.9)])


def chuoi_chien():
    c = Clay()
    for i, (x, z, yaw, up) in enumerate(((-0.10, 0.06, 20, 0), (0.02, 0.02, 14, 0), (0.13, -0.03, 24, 0), (0.0, 0.03, 100, 0.068))):
        c.ball((x, 0.038 + up, z), (0.05, 0.038, 0.145), "#e3972f", 3, 0.07, i, 0.8, yaw=yaw, spots=("#b9691a", 0.18))
    for x, _, z, _ in scatter(34, 0.17, 6):
        c.ball((x, 0.085, z), 0.006, "#fff1cc", 0)
    return lay(leaf_mat(0.3), (c, 0, 0), (drizzle(0.12, "#f2b01e", 3, 0.007), 0, 0.02, 10, 0.108))


# ---- salads
def goi_ga():
    return lay(Clay(), (lettuce(6, 0.21, 12, spread=330), 0, 0.02), (shredded(26, 0.13, "#fbe3bb", 16, 0.014, 0.11), 0, 0, 0, 0.055), (shredded(16, 0.12, "#ff9430", 17, 0.010, 0.10), 0, 0, 0, 0.08), (herbs(4, 0.10, 24), 0, 0.0, 0, 0.11))


def goi_tom():
    return lay(Clay(), (shredded(26, 0.16, "#d8f0a4", 18, 0.011, 0.12), 0, 0, 0, 0.0), (shredded(18, 0.14, "#ff9430", 19, 0.010, 0.10), 0, 0, 0, 0.03), (prawns(4, 0.10, size=1.15), 0, -0.01, 0, 0.05), (herbs(4, 0.10, 25), 0, 0.02, 0, 0.06), *[(cucumber(0.046), 0.22 * math.sin(k), -0.20 * math.cos(k)) for k in (-1.0, -0.45, 0.1, 0.65)])


# ---- drinks
def drink(colour, *top, rim=None, **kw):
    c = lay(glass(colour, **kw), *top, y=cup_top())
    return c.put(rim, (0.125, 0.335, -0.03), pitch=-62, yaw=-18) if rim and food.DISHES else c


def nuoc_cam():
    return drink("#ff9d1c", (ice(4, 0.05, 1), 0, 0, 0, -0.02), straw="#3aa655", rim=orange(0.08, 0.016))


def nuoc_dua_hau():
    return drink("#f2413d", (ice(4, 0.05, 2), 0, 0, 0, -0.02), straw="#3aa655", rim=melon(0.13))


def tra_dao():
    return drink("#e8812e", (ice(3, 0.045, 3), 0, 0, 0, -0.02), (peach(0.055), -0.02, -0.02, 20, 0.02), layers=[(0.35, "#f4a63a")], straw="#ffffff", rim=orange(0.075, 0.016))


def cacao_sua():
    return drink("#6b3a1f", (ice(4, 0.05, 4), 0, 0, 0, -0.02), (chocolate(2, 0.026), 0.0, -0.03, 20, 0.04), layers=[(0.28, "#fff3df"), (0.42, "#b98052")], straw="#ffffff")


def sinh_to_dua():
    return drink("#ffe27a", (pineapple_bits(3, 0.04, 3), 0, 0, 0, 0.0), foam="#fff6d0", straw="#ff5f57", rim=pineapple(0.08, 0.02))


def sua_bap():
    return drink("#ffd95a", (corn_bits(12, 0.06, 5), 0, 0, 0, -0.008), foam="#fff0b0", straw="#3aa655")


def sinh_to_chuoi():
    return drink("#fff0c2", (banana(0.04), -0.03, 0.0, 0, 0.0), (banana(0.04), 0.03, -0.03, 0, 0.006), (ice(2, 0.05, 4, 0.03), 0.02, 0.05), foam="#fffaf0", straw="#ffb21c")


# ---- sweet soups and fruit
def che(milk, *parts, body="#ef8fb2"):
    return soup(milk, *parts, trim=mix(body, "#ffffff", 0.45), body=body)


def che_chuoi():
    return che("#fff6e2", *[(banana(0.052, 0.022), x, z, yaw, 0.0) for x, _, z, yaw in scatter(8, 0.19, 7)], (scatter_beads("#f7ede0", 18, 0.2, 3), 0, 0))


def che_bap():
    return che("#fff3d6", (corn_bits(44, 0.2, 6), 0, 0, 0, -0.002), (scatter_beads("#ffffff", 14, 0.21, 4), 0, 0), body="#58b3c9")


def che_thai():
    return che("#ffc9d6", (ice(5, 0.10, 5, 0.036), 0, 0.03, 0, -0.02), (melon(0.10), -0.13, -0.05, 20, 0.0), (melon(0.09), 0.12, 0.05, -40, 0.0), (strawberry(0.04), 0.09, -0.12, 30, -0.01), (strawberry(0.036), -0.05, 0.13, 0, -0.01), (strawberry(0.036), -0.02, -0.15, -60, -0.01), body="#7a6fd0")


def scatter_beads(colour, n, r, seed):
    c = Clay()
    for x, _, z, _ in scatter(n, r, seed):
        c.ball((x, 0.004, z), 0.011, colour, 1, gloss=0.8)
    return c


def trai_cay():
    return lay(Clay(), *[(melon(0.15), -0.10 + 0.075 * i, 0.10 - 0.02 * i, -30 + 16 * i, 0.012 * i) for i in range(3)], *[(pineapple(0.075, 0.02), 0.14, 0.05 - 0.065 * i, 0, 0.014 * i) for i in range(3)],
               *[(banana(0.044, 0.02), -0.18 + 0.055 * i, -0.13 - 0.012 * i, 0, 0.01 * (i % 2)) for i in range(5)], (herbs(3, 0.09, 26), 0.03, 0.0, 0, 0.03))


# ---- more from the boats
def mien_ga():
    return noodle_soup("#e3c06a", (shredded(16, 0.09, "#f6dfb6", 21, 0.0125, 0.1), 0.06, 0.03, 0, 0.05), (mushroom(0.055), -0.10, -0.08, 20, 0.05), (mushroom(0.05), -0.02, -0.13, -30, 0.045), (mushroom(0.05), -0.14, 0.03, 70, 0.045),
                       (scallion(9, 0.2, 25), 0, 0, 0, 0.05), (herbs(3, 0.09, 28), 0.09, -0.09, 40, 0.05), noodle="#e9dcc0", seed=18, trim="#7a6fd0")


def mi_hai_san():
    return noodle_soup("#e0702a", (prawns(3, 0.07, size=1.15), -0.08, -0.03, 10, 0.045), (fish_fillet("#f6e2c0", 0.085, 0.05, 7), 0.10, 0.02, 60, 0.045), (scallion(8, 0.2, 26), 0, 0, 0, 0.05), (herbs(3, 0.09, 29), 0.02, 0.10, 0, 0.05),
                       noodle="#ffd75e", seed=19, trim="#2aa3a8")


def bun_bo_hue():
    return noodle_soup("#a92f16", (meat_slices(4, "#8a3d28", "#c98468", 0.085, 0.05), -0.05, -0.05, -25, 0.045), (pineapple_bits(4, 0.055, 6), 0.12, 0.03, 0, 0.05), (chilli(), 0.08, -0.14, 25, 0.02), (scallion(9, 0.2, 27), 0, 0, 0, 0.05),
                       (herbs(3, 0.10, 30), -0.03, 0.09, 0, 0.05), noodle="#fff6e2", seed=20, trim="#6f3a20")


def canh_khoai():
    return soup("#dfa04a", (stew_bits(5, 0.11, "#f7d566", 14, 0.05), -0.05, 0.02, 0, -0.015), (carrot(0.045, 0.03), 0.13, -0.06, 0, 0.004), (carrot(0.042, 0.03), 0.05, -0.16, 0, 0.004), (carrot(0.042, 0.03), 0.10, 0.13, 0, 0.004),
                (meat_slices(3, "#a8553d", "#dd9a80", 0.065, 0.045), -0.10, -0.12, 20, -0.005), (scallion(10, 0.2, 28), 0, 0, 0, 0.012), trim="#7a6fd0")


def canh_nam():
    return soup("#cfa860", (mushroom(0.065), -0.12, -0.05, 20, 0.0), (mushroom(0.06), -0.03, -0.14, -20, 0.0), (mushroom(0.06), -0.10, 0.10, 100, 0.0), (shredded(14, 0.08, "#f6dfb6", 22, 0.013, 0.1), 0.05, 0.03, 0, -0.004), (carrot(0.042, 0.03), 0.15, -0.07, 0, 0.004),
                (carrot(0.04, 0.03), 0.13, 0.13, 0, 0.004), (scallion(8, 0.2, 29), 0, 0, 0, 0.012), trim="#2aa3a8")


def clay_pot(sauce, *parts):
    return soup(sauce, *parts, trim="#5a2f1c", body="#9a4f2c")


def thit_kho():
    return clay_pot("#7a3412", (stew_bits(6, 0.13, "#a5482a", 15, 0.055), 0.0, -0.02, 0, -0.01), (boiled_egg(0.075), 0.10, 0.07, 30, 0.0), (boiled_egg(0.075), -0.11, 0.06, -20, 0.0), (boiled_egg(0.07), 0.05, -0.14, 10, 0.0), (chilli(), -0.12, -0.12, 30, 0.01), (scallion(6, 0.15, 30), 0, 0, 0, 0.05))


def ca_kho():
    return clay_pot("#6d2c10", (fish_fillet("#c26a2c", 0.115, 0.06, 8), 0.03, 0.07, 10, 0.0), (fish_fillet("#b65f27", 0.115, 0.06, 9), -0.02, -0.07, -8, 0.006), (onion_rings(4, 0.036, 13, spread=0.10), 0, 0, 0, 0.05), (chilli(), 0.12, -0.12, 25, 0.01), (scallion(9, 0.14, 31), 0, 0, 0, 0.05))


def banh_tom():
    cake = lambda k: lay(Clay().ball((0, 0.022, 0), (0.115, 0.026, 0.10), "#e2982f", 3, 0.09, k, gloss=0.35, spots=("#b9691a", 0.16)), (prawn(size=1.25), 0.0, 0.0, 40 * k, 0.034))
    return lay(leaf_mat(0.31), (cake(1), -0.12, 0.07, 0, 0.006), (cake(2), 0.09, 0.10, 0, 0.012), (cake(3), -0.02, -0.09, 0, 0.03), (dip("#d8661e", 0.08), 0.19, -0.10))


def bap_xao():
    c = Clay().ball((0, 0.01, 0), (0.20, 0.06, 0.18), "#e3a51c", 3, 0.05, 5)
    return lay(c, (corn_bits(70, 0.20, 8), 0, 0, 0, 0.012), (corn_bits(46, 0.13, 9), 0, 0, 0, 0.046), (prawns(3, 0.09, size=1.0), 0.0, 0.0, 0, 0.07), (onion_rings(3, 0.03, 14, spread=0.10), 0, 0, 0, 0.06), (scallion(16, 0.17, 32), 0, 0, 0, 0.055))


def cha_ca():
    cake = lambda k: Clay().ball((0, 0.024, 0), (0.092, 0.03, 0.092), "#dc9238", 3, 0.05, k, gloss=0.35, spots=("#b8651d", 0.14))
    return lay(Clay(), *[(cake(i), 0.13 * math.sin(i * TAU / 5), 0.13 * math.cos(i * TAU / 5), 40 * i, 0.012 * (i % 2)) for i in range(5)], (cake(6), 0, 0, 0, 0.04), (onion_rings(4, 0.034, 15, spread=0.08), 0, 0, 0, 0.082), (herbs(4, 0.10, 31), 0, 0.02, 0, 0.082))


def bot_chien():
    c = Clay().lathe([(0.235, 0.0), (0.24, 0.012), (0.22, 0.022), (0, 0.024)], ["#e9b12f", "#f7cf4a", "#ffe07a"], 26, gloss=0.4, wobble=lambda a, q, y: (q * (1 + 0.07 * math.sin(5 * a) + 0.03 * math.sin(11 * a)), y))
    return lay(c, (stew_bits(11, 0.17, "#e8b25a", 16, 0.042), 0, 0, 0, 0.0), (onion_rings(4, 0.032, 16, spread=0.12), 0, 0, 0, 0.05), (scallion(18, 0.19, 33), 0, 0, 0, 0.045), (drizzle(0.13, "#5a2a12", 3, 0.006), 0, 0, 15, 0.075))


def bap_luoc():
    return lay(leaf_mat(0.32), (corn_cob(0.34, 0.052), 0.0, 0.10, 8, 0.006), (corn_cob(0.34, 0.052), 0.02, -0.03, -6, 0.006), (corn_cob(0.32, 0.05), -0.02, -0.15, 5, 0.006))


def goi_bo():
    return lay(Clay(), *[(cucumber(0.05), 0.20 * math.sin(k), -0.20 * math.cos(k)) for k in (-1.3, -0.8, -0.3, 0.2, 0.7, 1.2)], (meat_slices(6, "#7c3a22", "#a9573c", 0.10, 0.05), 0.0, -0.03, 12, 0.012), (meat_slices(4, "#7c3a22", "#a9573c", 0.09, 0.05, seed=5), 0.02, 0.09, -14, 0.01),
               (onion_rings(6, 0.036, 17, spread=0.13), 0, 0.02, 0, 0.085), (herbs(4, 0.10, 32), 0, 0.03, 0, 0.09))


def banh_chuoi():
    c = Clay().lathe([(0.20, 0.0), (0.205, 0.02), (0.20, 0.09), (0.185, 0.102), (0, 0.104)], ["#8a4a1c", "#c07a34", "#a9622a", "#c98a45"], 26, gloss=0.4)
    return lay(c, *[(banana(0.052, 0.018), 0.125 * math.sin(i * TAU / 7), 0.125 * math.cos(i * TAU / 7), 0, 0.10) for i in range(7)], (banana(0.052, 0.018), 0, 0, 0, 0.10), (drizzle(0.14, "#fff3d6", 3, 0.006), 0, 0, 30, 0.12))


def sinh_to_dau():
    return drink("#ff8fa3", (strawberry(0.05), 0.0, -0.02, 160, 0.01), foam="#ffd9e0", straw="#ffffff", rim=strawberry(0.05))


def ep_ca_rot():
    return drink("#ff7414", (ice(3, 0.05, 6), 0, 0, 0, -0.02), straw="#3aa655", rim=carrot(0.065, 0.02))


def sinh_to_chuoi_dau():
    return drink("#ffb3a0", (banana(0.04), -0.04, 0.01, 0, 0.0), (strawberry(0.042), 0.04, -0.02, 160, 0.004), foam="#fff0c2", layers=[(0.45, "#ffe48a")], straw="#ff5f57")


def sua_mat_ong():
    return drink("#fffaf0", (ice(4, 0.05, 7), 0, 0, 0, -0.02), (drizzle(0.07, "#f0a01c", 4, 0.006), 0, 0, 0, 0.03), layers=[(0.22, "#f0a01c"), (0.34, "#f9d08a")], straw="#ffb21c")


# ---- what lies on a plate until the dish is whole: one part each, within 0.15 of the middle
PIECES = {
    "steam(Rice)": lambda: rice(0.145, 0.115, "#fffdf6", 2, 70), "pot(Noodles)": lambda: noodles(0.145, 0.085, "#fffaf0", 9, 12),
    "pot(Prawn)": lambda: prawns(3, 0.075, size=1.05), "pot(Meat)": lambda: meat_slices(4, "#b8654a", "#e2a78f", 0.08, 0.05), "pot(Chicken)": lambda: shredded(20, 0.10, "#fbe3bb", 16, 0.013, 0.1),
    "pan(Meat)": lambda: meat_slices(4, "#9a4524", grill=True, size=0.085, spread=0.05), "pan(Egg)": lambda: fried_egg(0.125), "pan(Chicken)": lambda: chicken_bits(7, 0.095, "#dc8f36", 5),
    "pan(Fish)": lambda: fish("#dc8f36", 0.32), "pan(Prawn)": lambda: prawns(3, 0.075, colour="#e8683a", size=1.1), "pan(Mushroom)": lambda: lay(Clay(), *[(mushroom(0.055), 0.085 * math.sin(a), 0.085 * math.cos(a), a * 57) for a in (0.3, 1.6, 2.8, 4.1, 5.3)]),
    "raw(Meat)": lambda: meat_slices(4, "#c4474a", "#eab0a8", 0.085, 0.05), "raw(Fish)": lambda: fish("#b9c6cf", 0.32, "#eef2f0", False), "raw(Prawn)": lambda: prawns(3, 0.075, colour="#93a7b3", size=1.1),
    "raw(Mushroom)": lambda: lay(Clay(), *[(mushroom(0.055, "#ecd9bd"), 0.085 * math.sin(a), 0.085 * math.cos(a), a * 57) for a in (0.3, 1.6, 2.8, 4.1, 5.3)]),
    "fry(Meat)": lambda: meat_slices(4, "#a8553d", "#dd9a80", 0.08, 0.05), "fry(Egg)": lambda: fried_egg(0.125, 4), "fry(Chicken)": lambda: chicken_bits(7, 0.095, "#e0a13f", 7),
    "fry(Prawn)": lambda: prawns(3, 0.075, colour="#e39a3c", size=1.1),
    **{f"bake(mix(Flour+Milk+{f}))": lambda make=make: lay(Clay().put(baguette(0.32)), (make(), 0, -0.05, 0, 0.09, 0.8)).put(baguette_lid(0.32), (0, 0.12, 0.075), pitch=34) for f, make in dict(  # the bread is open: what is baked in it shows
        Meat=lambda: meat_slices(4, "#a8553d", "#dd9a80", 0.08, 0.05), Egg=lambda: fried_egg(0.10, 4), Chicken=lambda: chicken_bits(7, 0.095, "#e0a13f", 7), Fish=lambda: fish_fillet("#e8a13f", 0.13, 0.07),
        Prawn=lambda: prawns(3, 0.075, colour="#e39a3c", size=1.1), Mushroom=lambda: lay(Clay(), *[(mushroom(0.055, "#d99a4c"), x, -0.02, 170 + 90 * x) for x in (-0.14, -0.05, 0.05, 0.14)])).items()},
    "Cucumber": lambda: slices(cucumber(0.055)), "Tomato": lambda: slices(tomato(0.058)), "Carrot": lambda: slices(carrot(0.05)), "Banana": lambda: slices(banana(0.05, 0.02)),
    "Lettuce": lambda: lettuce(5, 0.14, 11, spread=330), "BokChoy": lambda: lay(Clay(), (bok_choy(0.16), 0, -0.08)), "Onion": lambda: onion_rings(6, 0.045, 3, spread=0.09),
    "Melon": lambda: lay(Clay(), (melon(0.13), -0.05, -0.06, -25), (melon(0.13), 0.06, -0.05, 25, 0.02)), "Pineapple": lambda: lay(Clay(), (pineapple(0.075, 0.02), -0.05, 0.02), (pineapple(0.075, 0.02), 0.05, -0.02, 0, 0.018)),
    "Strawberry": lambda: lay(Clay(), (strawberry(0.05), -0.06, 0.03, 20), (strawberry(0.05), 0.06, 0.04, -40), (strawberry(0.05), 0.0, -0.06, 170)), "Ice": lambda: ice(5, 0.09, 5, 0.042),
}


def pancake(edge="#d9932f", rim="#efb95a", top="#d98f3a"):
    return Clay().lathe([(0.24, 0.0), (0.25, 0.012), (0.23, 0.022), (0, 0.024)], [edge, rim, top], 22, gloss=0.4)


def slices(one):
    return lay(Clay(), *[(one, 0.075 * math.sin(a), 0.075 * math.cos(a), 0, 0.006 * i) for i, a in enumerate((0.4, 1.7, 2.9, 4.2, 5.4))])
