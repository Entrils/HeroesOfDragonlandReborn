"""Bake the battlefield's linear HDR sky. Blender --background --python THIS -- PROJECT_ROOT."""
import math
import sys
from pathlib import Path

import bpy
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from create_borderwood_night import HEIGHT, WIDTH, TAU, direction, noise

root = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
output = root / 'Assets/Art/Environment/Resources/BorderwoodDusk.exr'
output.parent.mkdir(parents=True, exist_ok=True)
# Match BattlefieldAtmosphere's key light. Positive azimuth turns from +Z towards +X.
sun = direction(math.radians(73), math.radians(22))


def clouds(u, v):
    # Turbulent edges along a wind-sheared cloud deck.
    twist = noise(u*.94, v*.94, u*.16+6) - .5
    x, y = u + twist*.88, v + twist*.68
    density = 0
    for octave, weight in enumerate((.47, .24, .135, .076, .043, .024, .012)):
        density += weight * noise(x, y, x*.28+octave*3)
        x, y = 1.65*x-1.23*y+11, 1.23*x+1.65*y+5
    return density


def band(az, el):
    rays = direction(*np.broadcast_arrays(az, el))
    x, h, z = rays.transpose(2, 0, 1)
    dist = np.sqrt(np.maximum(0, 2-2*(rays @ sun)))
    elevation = np.maximum(0, h)
    horizon = np.exp(-elevation*5)
    aureole = np.exp(-dist*2.15)
    low = np.exp(-((elevation-.14)/.21)**2)
    # A finite horizon keeps the cloud frequency bounded at grazing angles.
    depth = 1.77/(.21+elevation)
    u, v = (x*.93-z*.37)*depth, (z*.93+x*.37)*depth*1.35
    density = clouds(u+3.4, v+1.1) + .064 - .135*np.exp(-(dist/.20)**2)
    cover = np.clip((density-.395)*5.3, 0, 1)
    cover = cover*cover*(3-2*cover)
    base = [.033, .071, .095] + horizon[..., None]*[.24, .235, .179]
    sky = base + (low*(.12+1.08*aureole))[..., None]*[1, .61, .22]
    sky += (aureole**2*1.95)[..., None]*[1, .56, .145]
    # The dark limb breaks through the sun, leaving a hot rim and a pearl of light.
    radius = .072
    edge = dist-radius
    occult = np.clip(.5-edge*580, 0, 1)
    sky *= 1-.985*occult[..., None]
    rim = 9*np.exp(-abs(edge)*450)+1.4*np.exp(-abs(edge)*100)
    flare = 2*np.exp(-((h-.32)/.038)**2 - (edge/.032)**2)
    sky += (rim + flare)[..., None]*[1, .78, .42]
    silver = np.exp(-((density-.45)/.06)**2)
    veil = .46 + .54*noise(u*8, v*8, u*.13)
    storm = [.023, .044, .058] + (.26*horizon)[..., None]*[.73, .8, .76]
    storm += (np.maximum(.74-density, 0)*veil)[..., None]*[.20, .25, .26]
    storm += ((.035+1.6*aureole**1.5)*(silver+.17)*veil)[..., None]*[1, .63, .22]
    sky += (storm-sky)*cover[..., None]
    # Crepuscular streaks converge on the obscured disc.
    slope = (x*sun[2]-z*sun[0]) / np.maximum(.045, sun[1]-h)
    rays = noise(slope*7, slope*.3, slope*.57+4)**2
    sky += (rays*np.clip((.34-h)*12, 0, 1)*aureole**2*.55)[..., None]*[1, .72, .37]
    fog = np.clip(1-h/.125, 0, 1)**2
    return sky*(1-fog[..., None])+fog[..., None]*[.18, .211, .206]


pixels = np.ones((HEIGHT, WIDTH, 4), dtype=np.float32)
azimuth = ((np.arange(WIDTH)+.5)/WIDTH-.5)*TAU
for row in range(HEIGHT//2, HEIGHT, 64):
    latitude = ((np.arange(row, row+64)+.5)/HEIGHT-.5)*math.pi
    pixels[row:row+64, :, :3] = band(azimuth, latitude[:, None])
pixels[:HEIGHT//2, :, :3] = [.18, .211, .206]
assert np.isfinite(pixels).all() and pixels.min() >= 0 and pixels.max() > 5
image = bpy.data.images.new('Borderwood dusk', WIDTH, HEIGHT, alpha=False, float_buffer=True)
image.colorspace_settings.name = 'Non-Color'
image.pixels.foreach_set(pixels.ravel())
scene = bpy.context.scene
settings = scene.render.image_settings
settings.file_format, settings.color_mode, settings.color_depth = 'OPEN_EXR', 'RGB', '16'
settings.exr_codec = 'ZIP'
image.save_render(str(output), scene=scene)
print(f'Wrote {output.name}, peak linear radiance {pixels.max():.2f}')
