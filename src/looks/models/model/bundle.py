"""Reads the models of a mod's prefabs from its asset bundle."""
from dataclasses import dataclass
from pathlib import Path

import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler


@dataclass
class Part:
    """A mesh and where one of the prefabs has it."""
    prefab: str
    path: str
    place: np.ndarray       # 4 x 4, from the mesh to the prefab, in metres
    name: str
    size: tuple             # as Unity gives the mesh's bounds
    points: np.ndarray
    normals: np.ndarray
    paint: np.ndarray
    submeshes: list


def local(transform):
    p, q, s = transform.m_LocalPosition, transform.m_LocalRotation, transform.m_LocalScale
    x, y, z, w = q.x, q.y, q.z, q.w
    turn = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    place = np.eye(4)
    place[:3, :3], place[:3, 3] = turn * [s.x, s.y, s.z], [p.x, p.y, p.z]
    return place


def inside(path):
    """The asset bundle that a mod keeps inside its DLL."""
    data = Path(path).read_bytes()
    start = data.index(b"UnityFS\0")
    size = data.index(b"\0", data.index(b"\0", start + 12) + 1) + 1      # after the format and two version texts
    return data[start:start + int.from_bytes(data[size:size + 8], "big")]


def parts(source, wanted):
    """Every mesh of the prefabs whose name is wanted, once. The source is a bundle's path or its content."""
    objects = {o.path_id: o for o in UnityPy.load(source if isinstance(source, bytes) else str(source)).objects}
    found = {}

    def walk(transform, place, route, prefab):
        thing = objects[transform.m_GameObject.path_id].read()
        route = f"{route}/{thing.m_Name}" if route else thing.m_Name
        for component in thing.m_Component:
            component = objects.get((component.component if hasattr(component, "component") else component).path_id)
            if component is None or component.type.name != "MeshFilter": continue
            number = component.read().m_Mesh.path_id
            if number in found or number not in objects: continue
            mesh = objects[number].read()
            reader = MeshHandler(mesh)
            reader.process()
            if not reader.m_Vertices or not reader.m_Normals or not reader.m_UV0: continue
            half = mesh.m_LocalAABB.m_Extent
            found[number] = Part(prefab, route, place, mesh.m_Name, (2 * half.x, 2 * half.y, 2 * half.z), np.array(reader.m_Vertices, float), np.array(reader.m_Normals, float)[:, :3],
                                 np.array(reader.m_UV0, float)[:, :2], [np.array(t, int).reshape(-1, 3) for t in reader.get_triangles()])
        for child in transform.m_Children:
            child = child.read()
            walk(child, place @ local(child), route, prefab)

    for o in objects.values():
        if o.type.name != "Transform": continue
        root = o.read()
        if root.m_Father.path_id: continue
        name = objects[root.m_GameObject.path_id].read().m_Name
        if wanted(name): walk(root, np.eye(4), "", name)
    return list(found.values())
