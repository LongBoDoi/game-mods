#!/usr/bin/env python3
"""What a probe run's trace.tsv says about the bots: the score, the dishes that did not go out, where each chef's time went, and
how long each kind of job took against its estimate. Usage: report.py [trace.tsv]; two traces (before, after) are put side by side."""
import collections, os, re, statistics, sys

HERE = os.path.dirname(os.path.abspath(__file__))
LAST = os.path.join(HERE, "../../../.tools/chefbots-work/probe-out/trace.tsv")


def read(path):
    rows = [line.split("\t") for line in open(path, encoding="utf-8", errors="ignore").read().split("\n")[:-1]]   # a run still going ends in half a line, or half a letter
    return [(r[0], float(r[1]), r[2:]) for r in rows if len(r) > 2]


def report(rows):
    """[(name, value)] in reading order."""
    out = []
    end = max(t for _, t, _ in rows)
    scores = [(t, int(f[0]), int(f[1])) for k, t, f in rows if k == "S"]
    for at in sorted({at for at in (60, 120, 240, 600) if at < end} | {end}):
        t, points, sent = max((s for s in scores if s[0] <= at + 0.1), default=(0, 0, 0))   # a row can come a frame late
        out.append((f"points at {t:.0f} s", points))
        out.append((f"dishes at {t:.0f} s", sent))
    orders = [(t, f) for k, t, f in rows if k == "O"]
    out.append(("expired", sum(f[0] == "expired" for _, f in orders)))
    out.append(("wrong dish sent", sum(f[0] == "failed" for _, f in orders)))
    out.append(("in order", sum(f[0] == "served" and f[-1] == "combo" for _, f in orders)))
    waiting, took = collections.defaultdict(list), []
    for name in re.findall(r"(\S.*?)\(\d+s\)", next((f[3] for k, _, f in rows if k == "S"), "")):   # on the board before the trace began
        waiting[name].append(0.0)
    for t, f in orders:
        if f[0] == "dealt":
            waiting[f[1]].append(t)
        elif f[0] == "served" and waiting[f[1]]:
            took.append(t - waiting[f[1]].pop(0))
    if took:
        out.append(("seconds from order to pass, median", round(statistics.median(took))))
    left = sorted((round(end - t), name) for name, ts in waiting.items() for t in ts)
    out.append(("still open, seconds", " ".join(f"{name}:{age}" for age, name in reversed(left)) or "-"))

    # the chefs, ten samples a second
    chefs = collections.defaultdict(list)
    for k, t, f in rows:
        if k == "C":
            chefs[f[0]].append((t, float(f[1]), float(f[2]), float(f[3]), f[6]))
    states, dashes, walked, moving = collections.Counter(), 0, 0.0, 0
    for samples in chefs.values():
        was = ""
        for (t0, x0, z0, _, _), (t, x, z, speed, doing) in zip(samples, samples[1:]):
            step = ((x - x0) ** 2 + (z - z0) ** 2) ** 0.5
            state = "working" if doing == "work" else "moving" if step > 0.15 else "standing"
            states[state] += 1
            if state == "moving":
                walked, moving = walked + step, moving + t - t0
            dashes += doing == "dash" and was != "dash"
            was = doing
    total = sum(states.values()) or 1
    for state in ("moving", "working", "standing"):
        out.append((f"% of the time {state}", round(100 * states[state] / total)))
    minutes = end * len(chefs) / 60
    out.append(("speed while moving, m/s", round(walked / max(moving, 0.1), 1)))
    out.append(("metres per dish", round(walked / max(scores[-1][2] if scores else 1, 1))))
    out.append(("dashes per chef and minute", round(dashes / minutes, 1)))

    thinks = [[float(x) for x in f[4:7]] for k, _, f in rows if k == "S" and len(f) > 6][1:]   # the first one counts from the start of the game
    if thinks:
        out.append(("planner, % of the run's time", round(100 * sum(x[0] for x in thinks) / sum(x[2] for x in thinks), 1)))
        out.append(("longest think, ms", round(max(x[1] for x in thinks))))

    lines = [f[0] for k, _, f in rows if k == "L"]
    count = lambda pattern: sum(re.search(pattern, s) is not None for s in lines)
    out.append(("throws per chef and minute", round(count(r"^máy \d+: ném ") / minutes, 1)))
    for name, pattern in (("throws into the pot", ": .* vào nồi trên .*\(dự đoán "), ("throws lost", r" mất \(vỡ"), ("throws that fell elsewhere", r"sàn, lệch (?!.*xuống sàn)|(?<!sàn), lệch (?!.*lên bàn)"),
                          ("throws another chef caught", r" bắt \(dự đoán (?!bắt)"), ("throws given up", ": thôi ném "), ("presses that did nothing", r": không được \("), ("stuck on the way", ": kẹt ở "),
                          ("could not face a station", ": không nhắm được "), ("times without a job", ": hết việc")):
        out.append((name, count(pattern)))
    jobs = collections.defaultdict(list)
    for s in lines:
        m = re.search(r": xong (.+?), ước ([\d.]+)s, thật ([\d.]+)s", s)
        if m:
            why = re.sub(r"\S+_\S+|_\S+| \(ném\)", "", m[1]).strip()
            jobs[why + (" thrown" if "(ném)" in m[1] else "")].append((float(m[2]), float(m[3])))
    for why, times in sorted(jobs.items(), key=lambda j: -sum(t for _, t in j[1])):
        guess, real = (statistics.mean(x) for x in zip(*times))
        out.append((f"job '{why}': n, guess, real", f"{len(times)}, {guess:.1f}, {real:.1f}"))
    reasons = collections.Counter(re.sub(r"\s+", " ", r).strip() for s in lines if s.startswith("chưa làm:") for r in s[9:].split(" | ") if r.strip())
    for reason, n in reasons.most_common(25):
        out.append((f"not done: {reason}", n))
    return out


if __name__ == "__main__":
    reports = [report(read(p)) for p in sys.argv[1:] or [LAST]]
    names = list(dict.fromkeys(name for r in reports for name, _ in r))
    for name in names:
        print(f"{name:<60}" + "  ->  ".join(str(dict(r).get(name, "-")) for r in reports))
