import os
import struct
import math

meshes_root = "ExtractedOutput/Meshes"

def is_valid_vec(v):
    return all(math.isfinite(c) and abs(c) < 1e7 for c in v)

def triangle_area_sq(p0, p1, p2):
    ax, ay, az = p1[0]-p0[0], p1[1]-p0[1], p1[2]-p0[2]
    bx, by, bz = p2[0]-p0[0], p2[1]-p0[1], p2[2]-p0[2]
    cx = ay*bz - az*by
    cy = az*bx - ax*bz
    cz = ax*by - ay*bx
    return cx*cx + cy*cy + cz*cz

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
                verts.append((x, -y, z) if is_valid_vec((x, y, z)) else (0.0, 0.0, 0.0))
        elif chunk_id == "VTXW0000":
            for i in range(data_count):
                if data_size == 16:
                    p_idx, u, v = struct.unpack("<H2x ff", data[pos + i*16 : pos + i*16 + 12])
                else:
                    p_idx, u, v = struct.unpack("<Iff", data[pos + i*data_size : pos + i*data_size + 12])
                if not (math.isfinite(u) and math.isfinite(v)):
                    u, v = 0.0, 0.0
                wedges.append((p_idx, u, 1.0 - v))
        elif chunk_id == "FACE0000":
            for i in range(data_count):
                w0, w1, w2 = struct.unpack("<HHH", data[pos + i*12 : pos + i*12 + 6])
                faces.append((w0, w1, w2))
        elif chunk_id == "FACE3200":
            for i in range(data_count):
                w0, w1, w2 = struct.unpack("<III", data[pos + i*16 : pos + i*16 + 12])
                faces.append((w0, w1, w2))
        pos = chunk_end

    if not verts or not faces or not wedges:
        return False

    valid_faces = []
    for w0, w1, w2 in faces:
        if w0 >= len(wedges) or w1 >= len(wedges) or w2 >= len(wedges):
            continue
        v0, v1, v2 = wedges[w0][0], wedges[w1][0], wedges[w2][0]
        if v0 >= len(verts) or v1 >= len(verts) or v2 >= len(verts):
            continue
        if v0 == v1 or v1 == v2 or v0 == v2:
            continue
        # تصفية المثلثات الصفرية التي تسبب ContainsNaN في UE5
        if triangle_area_sq(verts[v0], verts[v1], verts[v2]) < 1e-8:
            continue
        valid_faces.append((v0+1, w0+1, v1+1, w1+1, v2+1, w2+1))

    if not valid_faces:
        return False

    with open(obj_path, "w") as out:
        for v in verts:
            out.write(f"v {v[0]} {v[1]} {v[2]}\n")
        for w in wedges:
            out.write(f"vt {w[1]} {w[2]}\n")
        for v0, t0, v1, t1, v2, t2 in valid_faces:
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

print(f"Converted {count} clean pskx meshes to standard .obj files.")
