"""The cockpit windows, which Undertow keeps in its content pack (Undertow_*.nobp) and not in its refit files."""
import glob
import os

import numpy as np

import pack


def read(folder, unit, wanted=("UT_Canopy",)):
    """Meshes of one aircraft in the pack, as loose triangles with the name of each one's material ("EXT" is the game's glass)."""
    import UnityPy
    from UnityPy.helpers.MeshHelper import MeshHandler
    UnityPy.config.FALLBACK_UNITY_VERSION = "6000.3.28f1"
    pack_file = sorted(glob.glob(os.path.join(folder, "Undertow_*.nobp")))[-1]
    found = {}

    def material(link):
        try:
            return link.read().m_Name.split("_")[-1]
        except Exception:                                            # it lies in the game's own files
            return "EXT"

    def walk(spot):
        thing = spot.m_GameObject.read()
        if thing.m_Name in wanted:
            parts = {}
            for c in thing.m_Component:
                c = c.component if hasattr(c, "component") else c[1]
                if c.type.name in ("MeshFilter", "MeshRenderer"):
                    parts[c.type.name] = c.read()
            mesh = MeshHandler(parts["MeshFilter"].m_Mesh.read())
            mesh.process()
            v = np.array(mesh.m_Vertices, float)[:, :3]
            tris = [np.array(t).reshape(-1, 3) for t in mesh.get_triangles()]
            names = [material(m) for m in parts["MeshRenderer"].m_Materials]
            found[thing.m_Name] = v[np.concatenate(tris)], np.concatenate([[n] * len(t) for n, t in zip(names, tris)])
        for child in spot.m_Children:
            walk(child.read())

    for o in UnityPy.load(pack_file).objects:
        if o.type.name == "Transform":
            spot = o.read()
            if not spot.m_Father and spot.m_GameObject.read().m_Name == unit:
                walk(spot)
    if set(found) != set(wanted):
        raise ValueError(f"{unit} has no {set(wanted) - set(found)}")
    return found


def shape(name, pieces, materials):
    """One mesh for ModelFile.cs. materials: the renderer's, in order; None puts everything in one."""
    corners = np.concatenate([p.corners for p in pieces])
    normals = np.concatenate([p.normals for p in pieces])
    names = np.concatenate([p.materials for p in pieces])
    t = np.arange(len(corners) * 3).reshape(-1, 3)
    parts = [t] if materials is None else [t[names == m] for m in materials]
    return pack.mesh(name, corners.reshape(-1, 3), normals.reshape(-1, 3), corners.reshape(-1, 3)[:, [2, 1]] * .25, parts)
