"""Reads the models in a Unity bundle: parts = read(<file>). Needs UnityPy.

Boscali Summer keeps its aircraft in such bundles. README.md of each plane that uses this says which one it needs."""
import collections
import numpy as np
import UnityPy
from PIL import Image
from UnityPy.helpers.MeshHelper import MeshHandler

# Corners, normals and places in the picture of one mesh, seen from the model's root, and its triangles for each material.
Part = collections.namedtuple('Part', 'name v n uv faces')
Model = collections.namedtuple('Model', 'parts places materials')


class Material:
    def __init__(self, name, colours, numbers, pictures):
        self.name, self.colours, self.numbers, self._pictures = name, colours, numbers, pictures

    def picture(self, slot):
        """One of its pictures, or None."""
        found = self._pictures.get(slot)
        return found.read().image.convert('RGBA') if found else None

    def relief(self):
        """The relief with x in red and y in green. Unity keeps x in red times alpha."""
        image = self.picture('_BumpMap')
        if image is None:
            return None
        a = np.asarray(image).astype('f4')
        full = np.full(a.shape[:2], 255.)
        return Image.fromarray(np.stack([a[..., 0] * a[..., 3] / 255, a[..., 1], full, full], -1).round().astype('u1'))


def _local(t):
    q, p, s = t.m_LocalRotation, t.m_LocalPosition, t.m_LocalScale
    x, y, z, w = q.x, q.y, q.z, q.w
    m = np.eye(4)
    m[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                          [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * [s.x, s.y, s.z]
    m[:3, 3] = p.x, p.y, p.z
    return m


def read(path):
    objects = {o.path_id: o for o in UnityPy.load(path).objects}
    matrices, materials, parts, places = {}, {}, {}, {}

    def matrix(key):
        if key not in matrices:
            t = objects[key].read()
            father = t.m_Father.path_id
            matrices[key] = (matrix(father) if father in objects else np.eye(4)) @ _local(t)
        return matrices[key]

    def material(key):
        if key not in objects:
            return ''
        m = objects[key].read()
        if m.m_Name not in materials:
            saved = m.m_SavedProperties
            materials[m.m_Name] = Material(m.m_Name, {str(k): (c.r, c.g, c.b, c.a) for k, c in saved.m_Colors}, {str(k): f for k, f in saved.m_Floats},
                                           {str(k): objects[t.m_Texture.path_id] for k, t in saved.m_TexEnvs if t.m_Texture.path_id in objects})
        return m.m_Name

    for thing in objects.values():
        if thing.type.name != 'GameObject':
            continue
        thing = thing.read()
        kept = {}
        for pair in thing.m_Component:
            key = (pair.component if hasattr(pair, 'component') else pair[1]).path_id
            if key in objects:
                kept[objects[key].type.name] = objects[key]
        if 'Transform' not in kept:
            continue
        m = places[thing.m_Name] = matrix(kept['Transform'].path_id)
        if 'MeshRenderer' not in kept or 'MeshFilter' not in kept:
            continue
        mesh = kept['MeshFilter'].read().m_Mesh.path_id
        if mesh not in objects:
            continue
        mesh = MeshHandler(objects[mesh].read())
        mesh.process()
        if not mesh.m_Vertices:
            continue
        column = lambda a, wide: np.array(a, float).reshape(len(mesh.m_Vertices), -1)[:, :wide]
        v, turned = column(mesh.m_Vertices, 3), np.linalg.inv(m[:3, :3])
        n = column(mesh.m_Normals, 3) @ turned
        faces = [np.array(t, int).reshape(-1, 3) for t in mesh.get_triangles()]
        if np.linalg.det(m[:3, :3]) < 0:
            faces = [t[:, ::-1] for t in faces]
        uv = column(mesh.m_UV0, 2) if mesh.m_UV0 else np.zeros((len(v), 2))
        parts[thing.m_Name] = Part(thing.m_Name, v @ m[:3, :3].T + m[:3, 3], n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9), uv,
                                   list(zip([material(p.path_id) for p in kept['MeshRenderer'].read().m_Materials], faces)))
    return Model(parts, places, materials)


def wear(deck, finish, material, colour, detail, **more):
    """A finish of a cockpit that looks like this material, with pictures that are this wide: the colour, and the relief and gloss."""
    maps = {'colour': (material.picture('_BaseMap'), colour), 'relief': (material.relief(), detail), 'gloss': (material.picture('_MetallicGlossMap'), detail)}
    for kind, (image, size) in maps.items():
        if image is not None:
            deck.picture(f'{finish}-{kind}', image, min(size, image.width))
    deck.finish(finish, **{kind: f'{finish}-{kind}' for kind, (image, _) in maps.items() if image is not None}, **more)
