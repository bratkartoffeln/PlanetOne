"""Bake original seamless illustrative moon maps used in the Sol mission (NumPy and Pillow)."""
from pathlib import Path
import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parents[1] / "Assets/PlanetOne/Runtime/Resources/Sol"
LON, LAT = np.meshgrid((np.arange(1024)+.5)*2*np.pi/1024-np.pi,
                       np.pi/2-(np.arange(512)+.5)*np.pi/512)
XYZ = np.stack([np.cos(LAT)*np.sin(LON), np.sin(LAT), np.cos(LAT)*np.cos(LON)], axis=-1)

def noise(rng, frequency):
    field = np.zeros(LAT.shape)
    for _ in range(6):
        normal = rng.normal(size=3)
        field += np.sin(XYZ @ normal * frequency + rng.uniform(0, 2*np.pi))
    return field / 3

def mix(base, other, weight):
    weight = np.clip(weight, 0, 1)[...,None]
    return base*(1-weight)+np.array(other)*weight

def bake(code, light, dark, style):
    rng = np.random.default_rng(6061 if code=="TitanGround" else code)
    broad, fine, dust = (noise(rng,s) for s in (4,17,75))
    albedo = mix(np.array(light), dark, .4+.35*broad+.19*fine+.08*dust)
    if style == "haze":
        albedo = mix(albedo, [224,176,88], .36+.22*np.sin(LAT*4+broad*.48))
    elif style == "dunes":
        ridges = .5+.5*np.cos(XYZ[:,:,0]*95+6*broad+fine)
        albedo = mix(albedo, dark, .40*ridges)
        albedo = mix(albedo,[43,43,33],np.clip((abs(XYZ[:,:,1])-.68)*5,0,1)*np.clip(2*broad,0,1))
    else:
        if style in ("ice","grooves"):
            for j in range(12):
                axis = rng.normal(size=3)
                axis /= np.linalg.norm(axis)
                fault = abs(XYZ @ axis-rng.uniform(-.75,.75)+.034*broad+.009*fine)
                albedo = mix(albedo, dark, .55*np.exp(-fault*75))
                albedo = mix(albedo, light, .46*np.exp(-abs(fault-.012)*150))
        for _ in range(75 if style in ("craters","lava") else 28):
            axis = rng.normal(size=3)
            axis /= np.linalg.norm(axis)
            radius = rng.uniform(.015,.14)
            d = np.sqrt(np.maximum(0,2-2*(XYZ @ axis)))/radius
            if style == "lava":
                albedo = mix(albedo,[159,61,24], .76*np.exp(-((d-.84)/.29)**2))
                albedo = mix(albedo,[50,43,38],np.clip((.65-d)*5,0,1))
            else:
                albedo = mix(albedo, dark, .55*np.exp(-(d/.76)**4))
                albedo = mix(albedo, light, .84*np.exp(-((d-.93)/.15)**2))
    albedo *= (1+.028*dust)[...,None]
    Image.fromarray(np.uint8(np.clip(albedo,0,255))).save(OUT/(str(code)+".jpg"),quality=90,optimize=True)

if __name__ == "__main__":
    for world in [
        (501,(224,198,103),(174,137,64),"lava"), (502,(223,216,185),(135,94,71),"ice"),
        (503,(176,172,160),(83,80,74),"grooves"), (504,(157,146,133),(57,55,53),"craters"),
        (605,(220,222,215),(134,143,150),"craters"), (606,(190,143,72),(164,116,60),"haze"),
        ("TitanGround",(161,130,79),(62,55,47),"dunes"),
        (703,(174,170,165),(93,91,92),"grooves"), (704,(165,150,141),(63,63,69),"craters"),
        (801,(204,193,183),(145,143,151),"ice")]:
        bake(*world)
