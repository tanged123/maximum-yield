"""Reads from the installed weapon pack where each part of a weapon sits and how large it is. Nothing of the pack is copied."""

import struct

import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler


def bundle(dll):
    """The pack keeps its asset bundle inside its DLL."""
    data = open(dll, "rb").read()
    start = data.index(b"UnityFS\0")
    at = start + 12
    for _ in range(2):  # two version texts
        at = data.index(b"\0", at) + 1
    (size,) = struct.unpack(">q", data[at : at + 8])
    return data[start : start + size]


def place(transform):
    """The 4 x 4 matrix of a transform in its parent."""
    p, q, s = transform.m_LocalPosition, transform.m_LocalRotation, transform.m_LocalScale
    x, y, z, w = q.x, q.y, q.z, q.w
    turn = [
        [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
        [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
        [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)],
    ]
    m = np.eye(4)
    m[:3, :3] = np.array(turn) * [s.x, s.y, s.z]
    m[:3, 3] = [p.x, p.y, p.z]
    return m


def parts(environment, weapon):
    """{path under the prefab: (matrix in the weapon, lowest corner, highest corner)} of every part that has a mesh"""
    (address,) = [a for a in environment.container if a.endswith(f"/{weapon}.prefab")]
    prefab = environment.container[address].read()
    found = {}

    def walk(transform, matrix, path):
        thing = transform.m_GameObject.read()
        matrix = matrix @ place(transform)
        for component in thing.m_Component:
            component = getattr(component, "component", component)
            if component.type.name != "MeshFilter":
                continue
            handler = MeshHandler(component.read().m_Mesh.read())
            handler.process()
            points = np.array(handler.m_Vertices) @ matrix[:3, :3].T + matrix[:3, 3]
            found[path] = matrix, points.min(0), points.max(0)
        for child in transform.m_Children:
            child = child.read()
            name = child.m_GameObject.read().m_Name
            walk(child, matrix, f"{path}/{name}" if path else name)

    first = getattr(prefab.m_Component[0], "component", prefab.m_Component[0])
    walk(first.read(), np.eye(4), "")
    return found
