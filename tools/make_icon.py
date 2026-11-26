"""Build the small LegacyMP launcher icon without external image tools."""
from pathlib import Path
import struct


def inside_round(x, y, size):
    radius = size * 0.18
    cx = min(max(x, radius), size - radius)
    cy = min(max(y, radius), size - radius)
    return (x - cx) ** 2 + (y - cy) ** 2 <= radius ** 2


def pixel(x, y, size):
    # Orange L: one letter, one accent, legible even at tray size.
    if not inside_round(x, y, size):
        return 0, 0, 0, 0
    u, v = x / size, y / size
    orange = (233, 67, 10, 255)
    if (0.29 <= u <= 0.43 and 0.24 <= v <= 0.76) or (0.29 <= u <= 0.75 and 0.62 <= v <= 0.76):
        return orange
    return 15, 15, 15, 255


def image(size):
    rows = bytearray()
    for y in range(size - 1, -1, -1):
        for x in range(size):
            r, g, b, a = pixel(x + 0.5, y + 0.5, size)
            rows.extend((b, g, r, a))
    mask_stride = ((size + 31) // 32) * 4
    mask = bytearray(mask_stride * size)
    for y in range(size):
        for x in range(size):
            if not inside_round(x + 0.5, size - y - 0.5, size):
                mask[y * mask_stride + x // 8] |= 0x80 >> (x % 8)
    header = struct.pack('<IiiHHIIiiII', 40, size, size * 2, 1, 32, 0, len(rows), 0, 0, 0, 0)
    return header + rows + mask


def main():
    sizes = (16, 32, 48, 64)
    blobs = [image(size) for size in sizes]
    data = bytearray(struct.pack('<HHH', 0, 1, len(sizes)))
    offset = 6 + 16 * len(sizes)
    for size, blob in zip(sizes, blobs):
        data.extend(struct.pack('<BBBBHHII', size, size, 0, 0, 1, 32, len(blob), offset))
        offset += len(blob)
    for blob in blobs:
        data.extend(blob)
    Path(__file__).resolve().parents[1].joinpath('launcher', 'LegacyMP.ico').write_bytes(data)


if __name__ == '__main__':
    main()
