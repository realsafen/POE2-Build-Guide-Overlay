"""Draws src/icon.ico: a dark tile with two golden chevrons, "one step up". Small sizes are drawn for their own pixels, not made smaller.   make-icon.py OUT.ico [PREVIEW.png]"""
import io, struct, sys
from PIL import Image, ImageDraw

DARK, EDGE, GOLD, PALE = (0x1B, 0x16, 0x11, 255), (0x7A, 0x5A, 0x24, 255), (0xF3, 0xBF, 0x57, 255), (0xB9, 0x86, 0x2F, 255)

def draw(n):
    k = 16; s = n * k; im = Image.new('RGBA', (s, s), (0, 0, 0, 0)); d = ImageDraw.Draw(im); line = max(1, round(n / 28)) * k
    d.rounded_rectangle((0, 0, s - 1, s - 1), radius=s * .2, fill=EDGE); d.rounded_rectangle((line, line, s - 1 - line, s - 1 - line), radius=s * .2 - line, fill=DARK)
    # tip of the upper one, tip of the lower one, how far the sides go down, how thick: whole pixels where every pixel counts
    one, two, rise, thick = {16: (3, 8, 3, 3), 20: (4, 10, 4, 3), 24: (4, 12, 5, 4), 32: (6, 16, 7, 5), 40: (8, 20, 8, 6)}.get(n, (.19 * n, .49 * n, .22 * n, .15 * n)); c, half = n / 2, round(.3 * n)
    for tip, colour in ((one, GOLD), (two, PALE)): d.polygon([(x * k, y * k) for x, y in ((c, tip), (c + half, tip + rise), (c + half, tip + rise + thick), (c, tip + thick), (c - half, tip + rise + thick), (c - half, tip + rise))], fill=colour)
    return im.resize((n, n), Image.LANCZOS)

def bmp(im):                                                          # as Windows has kept small icons since XP: 32 bit, upside down, and an empty mask
    n = im.width; px = im.transpose(Image.FLIP_TOP_BOTTOM).tobytes('raw', 'BGRA'); row = (n + 31) // 32 * 4
    return struct.pack('<IiiHHIIiiII', 40, n, n * 2, 1, 32, 0, len(px) + row * n, 0, 0, 0, 0) + px + bytes(row * n)

def png(im): b = io.BytesIO(); im.save(b, 'PNG', optimize=True); return b.getvalue()

sizes = [16, 20, 24, 32, 40, 48, 64, 256]; parts = [(n, draw(n)) for n in sizes]; data = [png(i) if n == 256 else bmp(i) for n, i in parts]; at = 6 + 16 * len(data); head = struct.pack('<HHH', 0, 1, len(data))
for (n, _), b in zip(parts, data): head += struct.pack('<BBBBHHII', n % 256, n % 256, 0, 0, 1, 32, len(b), at); at += len(b)
open(sys.argv[1], 'wb').write(head + b''.join(data))
if len(sys.argv) > 2:
    p = Image.new('RGBA', (900, 300), (60, 64, 70, 255)); x = 10
    for n, i in parts:
        if n == 256: p.paste(i, (630, 20), i); continue
        p.paste(i, (x, 10), i); z = i.resize((n * 4, n * 4), Image.NEAREST) if n <= 24 else i; p.paste(z, (x, 100), z); x += max(n * 4 if n <= 24 else n, n) + 10
    p.save(sys.argv[2])
