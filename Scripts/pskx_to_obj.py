import os
import struct

meshes_root = "ExtractedOutput/Meshes"

def convert_pskx_to_obj(pskx_path, obj_path):
    with open(pskx_path, "rb") as f:
        data = f.read()

    verts = []
    wedges = []
    faces = []
    pos = 0
    while pos + 32 <= len(data):
        chunk_id = data[pos:pos+20].split(b'\x00')[0].decode('ascii', errors='ignore')
        type_flag, data_size, data_count = struct.unpack("<III", data[pos+20:pos+32])
        pos += 32
        chunk_end = pos + data_size * data_count
        if chunk_end > len(data):
            break

        if chunk_id == "PNTS0000":
            for i in range(data_count):
                x, y, z = struct.unpack("<fff", data[pos + i*12 : pos + (i+1)*12])
                verts.append((x, -y, z))
        elif chunk_id == "VTXW0000":
            for i in range(data_count):
                p_idx, u, v = struct.unpack("<Hff", data[pos + i*16 : pos + i*16 + 10])
                wedges.append((p_idx, u, 1.0 - v))
        elif chunk_id == "FACE0000":
            for i in range(data_count):
                w0, w1, w2 = struct.unpack("<HHH", data[pos + i*12 : pos + i*12 + 6])
                faces.append((w0, w1, w2))
        pos = chunk_end

    if not verts or not faces:
        return False

    with open(obj_path, "w") as out:
        for v in verts:
            out.write(f"v {v[0]} {v[1]} {v[2]}\n")
        for w in wedges:
            out.write(f"vt {w[1]} {w[2]}\n")
        for fc in faces:
            v0, v1, v2 = wedges[fc[0]][0] + 1, wedges[fc[1]][0] + 1, wedges[fc[2]][0] + 1
            t0, t1, t2 = fc[0] + 1, fc[1] + 1, fc[2] + 1
            out.write(f"f {v0}/{t0} {v2}/{t2} {v1}/{t1}\n")
    return True

count = 0
for root, _, files in os.walk(meshes_root):
    for file in files:
        if file.lower().endswith((".pskx", ".psk")):
            src = os.path.join(root, file)
            dst = os.path.splitext(src)[0] + ".obj"
            if convert_pskx_to_obj(src, dst):
                count += 1

print(f"Converted {count} pskx meshes to standard .obj files.")
