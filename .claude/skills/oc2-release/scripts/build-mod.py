#!/usr/bin/env python3
"""mcs build of one Overcooked2/<Mod> on the Mac, read from that mod's build.cmd (refs, resources, sources).
Usage: build-mod.py <Mod> <outdir>. Handles %MANAGED%/%CORE% refs, /resource:, ChefSkills' %ICONS%,
GraphicsPlus' Previews loop and "%~dp0...*.cs" globs. Other /r: paths (e.g. RandomLevel's OC2DIYLevel) fail loudly."""
import glob, os, re, subprocess, sys

mod, out = sys.argv[1], sys.argv[2]
src = os.path.join(subprocess.check_output(['git', '-C', os.path.dirname(os.path.abspath(__file__)), 'rev-parse', '--show-toplevel'], text=True).strip(), 'Overcooked2', mod)
game = os.path.expanduser('~/Library/Application Support/Steam/steamapps/common/Overcooked! 2')
M = os.path.join(game, 'Overcooked2.app/Contents/Resources/Data/Managed')
C = os.path.join(game, 'BepInEx/core')
cmd = open(os.path.join(src, 'build.cmd'), encoding='utf-8', errors='replace').read()

def path(p):
    p = p.replace('%CHEFSKILLS%', os.environ.get('CHEFSKILLS', os.path.join(game, 'BepInEx/plugins/ChefSkills/ChefSkills.dll'))).replace('%~dp0', src + '/').replace('%MANAGED%', M).replace('%CORE%', C).replace('\\', '/')
    assert '%' not in p, 'unhandled variable in ' + p
    return p

refs = ['-r:' + path(r) for r in re.findall(r'^\s*/r:"([^"]+)"', cmd, re.M)]
res = ['-resource:%s,%s' % (path(f), n) for f, n in re.findall(r'^\s*/resource:"([^"]+)",(\S+)', cmd, re.M)]
if '%ICONS%' in cmd and os.path.exists(os.path.join(src, 'Art/SpecialIcons.png')):
    res.append('-resource:%s/Art/SpecialIcons.png,ChefSkills.SpecialIcons.png' % src)
if 'previews.rsp' in cmd:
    for f in sorted(glob.glob(src + '/Previews/*.jpg') + glob.glob(src + '/Previews/*.tsv')):
        res.append('-resource:%s,GraphicsPlus.preview.%s' % (f, os.path.basename(f)))
if 'news.rsp' in cmd:
    for f in sorted(glob.glob(src + '/News/*.jpg')):
        res.append('-resource:%s,ModUpdater.news.%s' % (f, os.path.basename(f)))
srcs = []
for line in re.findall(r'^\s*("%~dp0[^\n]*\.cs")\s*$', cmd, re.M):
    for g in re.findall(r'"([^"]+)"', line):
        srcs += sorted(glob.glob(path(g)))
assert srcs and refs, 'nothing parsed from build.cmd'
os.makedirs(out, exist_ok=True)
dll = os.path.join(out, mod + '.dll')
args = ['mcs', '-nologo', '-noconfig', '-nostdlib+', '-target:library', '-optimize+', '-langversion:5',
        '-out:' + dll] + refs + res + srcs
r = subprocess.run(args)
sys.exit(r.returncode)
