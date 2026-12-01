"""Reproduce the creek loop from kurt's stream1.ogg (CC BY 3.0).

Dependencies: numpy, soundfile. Usage: python PrepareMoonlitCreek.py input.ogg output.wav
Obtain source from https://opengameart.org/content/stream-sounds.
"""
import argparse
import numpy as np
import soundfile as sf

parser = argparse.ArgumentParser()
parser.add_argument("source")
parser.add_argument("output")
args = parser.parse_args()
samples, sample_rate = sf.read(args.source, always_2d=True)
samples = samples.mean(axis=1)
rate = 32000
samples = np.interp(
    np.arange(int(len(samples) * rate / sample_rate)) * sample_rate / rate,
    np.arange(len(samples)), samples)
overlap = rate
phase = np.linspace(0, np.pi / 2, overlap)
crossfade = samples[-overlap:] * np.cos(phase) + samples[:overlap] * np.sin(phase)
loop = np.concatenate((samples[overlap:-overlap], crossfade))
peak = np.max(np.abs(loop))
if peak > 0:
    loop *= .5 / peak
sf.write(args.output, loop, rate, subtype="PCM_16")
print(sf.info(args.output))
