"""Thins out the hull's dense mesh. pymeshlab and Blender's bpy can't be loaded in one process, so assemble.py runs this in another."""


def thin(points, faces, count):
    """Slow, but it doesn't fold faces over on the large flat sides, and it leaves the open edge in the middle where it is."""
    import pymeshlab
    mesh = pymeshlab.MeshSet(verbose=False)
    mesh.add_mesh(pymeshlab.Mesh(points, faces))
    mesh.meshing_merge_close_vertices(threshold=pymeshlab.PureValue(1e-5))
    mesh.meshing_decimation_quadric_edge_collapse(targetfacenum=count, preservenormal=True, preserveboundary=True, boundaryweight=2.,
                                                  qualitythr=.3)
    return mesh.current_mesh().vertex_matrix().copy(), mesh.current_mesh().face_matrix().astype(int)
