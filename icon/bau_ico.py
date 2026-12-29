"""Baut hochkant.ico aus icon.svg und icon-klein.svg (bis 24 px). Aufruf: python bau_ico.py <render_png.py>"""
import subprocess, sys, struct, pathlib
from concurrent.futures import ThreadPoolExecutor
from PIL import Image
def dib(p, s):
    """Klassisches 32-Bit-BMP, weil GDI+ kleine PNG-Bilder in ICO-Dateien als Rauschen zeichnet."""
    im = Image.open(p).convert("RGBA"); px = im.transpose(Image.FLIP_TOP_BOTTOM).tobytes("raw", "BGRA")
    row = (s + 31) // 32 * 4; a = im.getchannel("A").load(); mask = b""
    for y in range(s - 1, -1, -1):
        bits = "".join("1" if a[x, y] == 0 else "0" for x in range(s)).ljust(row * 8, "0")
        mask += int(bits, 2).to_bytes(row, "big")
    return struct.pack("<IiiHHIIiiII", 40, s, s * 2, 1, 32, 0, len(px) + len(mask), 0, 0, 0, 0) + px + mask
out = pathlib.Path("png"); out.mkdir(exist_ok=True)
def frame(s):
    p = out / f"{s}.png"
    subprocess.run([sys.executable, sys.argv[1], "icon-klein.svg" if s <= 24 else "icon.svg", "-o", str(p), "--size", str(s)],
                   check=True, stdout=subprocess.DEVNULL)
    d = p.read_bytes(); assert struct.unpack(">II", d[16:24]) == (s, s)
    return s, (d if s >= 128 else dib(p, s))
with ThreadPoolExecutor(3) as ex: frames = list(ex.map(frame, [16, 20, 24, 32, 40, 48, 64, 128, 256]))
off = 6 + 16 * len(frames); head = struct.pack("<HHH", 0, 1, len(frames)); body = b""
for s, d in frames:
    head += struct.pack("<BBBBHHII", s % 256, s % 256, 0, 0, 1, 32, len(d), off + len(body)); body += d
pathlib.Path("hochkant.ico").write_bytes(head + body)
print("Groessen:", [s for s, _ in frames])
