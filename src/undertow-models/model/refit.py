"""Reads and writes Undertow's aircraft files (models/*.utrefit, "UTRF" version 1)."""
import gzip
import struct

import numpy as np


def read(path):
    with open(path, "rb") as f:
        d = f.read()
    if d[:2] == b"\x1f\x8b":
        d = gzip.decompress(d)
    at = 0

    def take(form):
        nonlocal at
        r = struct.unpack_from("<" + form, d, at)
        at += struct.calcsize("<" + form)
        return r if len(r) > 1 else r[0]

    def text():
        nonlocal at
        n = take("i")
        at += n
        return d[at - n:at].decode()

    def many(kind, n):
        nonlocal at
        r = np.frombuffer(d, kind, n, at)
        at += r.nbytes
        return r

    if take("Ii") != (0x46525455, 1):
        raise ValueError("not a UTRF file")
    out = dict(kind=take("B"), key=text(), palette={}, entries=[])
    for _ in range(take("i")):
        name = text()
        out["palette"][name] = take("6fB")
    for _ in range(take("i")):
        e = dict(part=text(), lod=take("B"), pivot=take("3f"))
        n = take("i")
        e["v"], e["n"], e["uv"] = many("<f4", n * 3).reshape(-1, 3), many("<f4", n * 3).reshape(-1, 3), many("<f4", n * 2).reshape(-1, 2)
        e["tris"] = [(text(), many("<i4", take("i")).reshape(-1, 3)) for _ in range(take("i"))]
        out["entries"].append(e)
    if at != len(d):
        raise ValueError("the file is longer than expected")
    return out


def write(path, data):
    text = lambda s: struct.pack("<i", len(s.encode())) + s.encode()
    out = [struct.pack("<IiB", 0x46525455, 1, data["kind"]), text(data["key"]), struct.pack("<i", len(data["palette"]))]
    out += [text(name) + struct.pack("<6fB", *v) for name, v in data["palette"].items()]
    out.append(struct.pack("<i", len(data["entries"])))
    for e in data["entries"]:
        out += [text(e["part"]), struct.pack("<B3fi", e["lod"], *e["pivot"], len(e["v"]))]
        out += [np.asarray(e[k], "<f4").tobytes() for k in ("v", "n", "uv")]
        out.append(struct.pack("<i", len(e["tris"])))
        for name, t in e["tris"]:
            t = np.asarray(t, "<i4")
            out.append(text(name) + struct.pack("<i", t.size) + t.tobytes())
    with open(path, "wb") as f:
        f.write(gzip.compress(b"".join(out), 9, mtime=0))
