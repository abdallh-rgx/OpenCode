import unreal
import json
import os

layout_file = "/github/workspace/ExtractedOutput/erangel_layout.json"
meshes_root = "/github/workspace/ExtractedOutput/Meshes"

asset_tools = unreal.AssetToolsHelpers.get_asset_tools()
editor_level_lib = unreal.EditorLevelLibrary()

# 1. إنشاء خريطة جديدة
world_path = "/Game/Athena/Maps/Erangel_Main"
unreal.EditorLevelLibrary.new_level(world_path)

with open(layout_file, "r") as f:
    placements = json.load(f)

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

    # البحث عن ملف gltf المطابق في مجلد التصدير
    for root, _, files in os.walk(meshes_root):
        for file in files:
            if file.lower() == f"{mesh_name.lower()}.gltf":
                task = unreal.AssetImportTask()
                task.filename = os.path.join(root, file)
                task.destination_path = dest_path
                task.destination_name = mesh_name
                task.automated = True
                task.save = True
                task.replace_existing = True
                asset_tools.import_asset_tasks([task])
                asset = unreal.EditorAssetLibrary.load_asset(full_ue5_path)
                imported_cache[ue4_mesh_path] = asset
                return asset
    return None

print(f"Building Erangel with {len(placements)} actors...")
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

print(f"Spawned {spawned} actors successfully.")
unreal.EditorLevelLibrary.save_current_level()
