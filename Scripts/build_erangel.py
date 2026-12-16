import unreal
import json
import os

layout_file = "/github/workspace/ExtractedOutput/erangel_layout.json"
meshes_root = "/github/workspace/ExtractedOutput/Meshes"

asset_tools = unreal.AssetToolsHelpers.get_asset_tools()
editor_level_lib = unreal.EditorLevelLibrary()

world_path = "/Game/Athena/Maps/Erangel_Main"
unreal.EditorLevelLibrary.new_level(world_path)

with open(layout_file, "r") as f:
    placements = json.load(f)

mesh_map = {}
for root, _, files in os.walk(meshes_root):
    for file in files:
        if file.lower().endswith((".gltf", ".glb")):
            key = os.path.splitext(file)[0].lower()
            mesh_map[key] = os.path.join(root, file)

print(f"Found {len(mesh_map)} glTF/glb files on disk.")

imported_cache = {}

def get_or_import_mesh(ue4_mesh_path):
    if ue4_mesh_path in imported_cache:
        return imported_cache[ue4_mesh_path]
    
    mesh_name = ue4_mesh_path.split(".")[-1]
    dest_path = "/Game/Erangel/Meshes"
    full_ue5_path = f"{dest_path}/{mesh_name}.{mesh_name}"
    
    if unreal.EditorAssetLibrary.does_asset_exist(full_ue5_path):
        asset = unreal.EditorAssetLibrary.load_asset(full_ue5_path)
        imported_cache[ue4_mesh_path] = asset
        return asset

    src_file = mesh_map.get(mesh_name.lower())
    if src_file and os.path.exists(src_file):
        task = unreal.AssetImportTask()
        task.filename = src_file
        task.destination_path = dest_path
        task.destination_name = mesh_name
        task.automated = True
        task.save = True
        task.replace_existing = True

        asset_tools.import_asset_tasks([task])
        
        # التحقق من الأصول المستوردة حتى لو أضاف المحرك لاحقة للاسم
        if task.imported_object_paths:
            asset = unreal.EditorAssetLibrary.load_asset(task.imported_object_paths[0])
            imported_cache[ue4_mesh_path] = asset
            return asset

    imported_cache[ue4_mesh_path] = None
    return None

print(f"Building Erangel with {len(placements)} placements...")
spawned = 0
for item in placements:
    mesh_asset = get_or_import_mesh(item["Mesh"])
    if mesh_asset and isinstance(mesh_asset, unreal.StaticMesh):
        loc = unreal.Vector(item["Loc"][0], item["Loc"][1], item["Loc"][2])
        rot = unreal.Rotator(item["Rot"][2], item["Rot"][0], item["Rot"][1])
        scale = unreal.Vector(item["Scale"][0], item["Scale"][1], item["Scale"][2])
        
        actor = editor_level_lib.spawn_actor_from_object(mesh_asset, loc, rot)
        if actor:
            actor.set_actor_scale3d(scale)
            spawned += 1

print(f"Imported {len([v for v in imported_cache.values() if v is not None])} unique meshes and spawned {spawned} actors successfully.")
unreal.EditorAssetLibrary.save_directory("/Game/Erangel", only_if_is_dirty=False, recursive=True)
unreal.EditorLevelLibrary.save_current_level()
