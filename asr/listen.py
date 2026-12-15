"""Recognize in-memory 16 kHz mono PCM. The pet owns the pipes and idle timeout."""
from pathlib import Path
from functools import lru_cache
import struct
import sys
import re

root = Path(__file__).resolve().parent
sys.path.insert(0, str(root / "lib"))
import numpy as np
import sherpa_onnx


@lru_cache(maxsize=1)
def recognizer():
    return sherpa_onnx.OfflineRecognizer.from_sense_voice(
        model=str(root/"model.int8.onnx"), tokens=str(root/"tokens.txt"),
        language="zh", use_itn=True, num_threads=3)


def transcribe(pcm):
    if not 8000 <= len(pcm) <= 960000 or len(pcm) % 2:
        return ""
    samples = np.frombuffer(pcm, dtype="<i2").astype(np.float32) / 32768
    blocks = samples[:len(samples)//320*320].reshape(-1, 320)
    levels = np.sqrt(np.mean(blocks**2, axis=1))
    active = np.flatnonzero(levels > max(.002, levels.max() * .035))
    if len(active) < 7:
        return ""
    samples = samples[max(0, active[0]-12)*320:(active[-1]+14)*320]
    samples *= min(12, .85 / max(.001, np.abs(samples).max()))
    engine = recognizer()
    stream = engine.create_stream()
    stream.accept_waveform(16000, samples)
    engine.decode_stream(stream)
    text = re.sub(r"<\|[^|]+\|>", "", stream.result.text).strip()
    return text if re.search(r"[\w\u4e00-\u9fff]", text) else ""


def serve():
    recognizer()
    while True:
        header = sys.stdin.buffer.read(4)
        if len(header) != 4:
            return
        size, = struct.unpack("<I", header)
        if size > 960000:
            return
        pcm = sys.stdin.buffer.read(size)
        if len(pcm) != size:
            return
        result = " ".join(transcribe(pcm).splitlines())
        sys.stdout.buffer.write(result.encode("utf-8") + b"\n")
        sys.stdout.buffer.flush()
        del pcm


if __name__ == "__main__":
    if sys.argv[1:] == ["--worker"]:
        serve()
    else:
        sys.stdout.buffer.write(transcribe(sys.stdin.buffer.read(960001)).encode("utf-8"))
