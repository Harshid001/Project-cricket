using UnityEditor;

namespace CricketArena.EditorTools
{
    /// <summary>Imports generated cricket character FBXs as editable Unity Humanoid rigs.</summary>
    public sealed class CricketCharacterModelImportSettings : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/_Cricket/Art/Characters/Players/", System.StringComparison.OrdinalIgnoreCase))
                return;

            if (!assetPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) return;

            ModelImporter importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.optimizeGameObjects = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importBlendShapes = true;
            // Smooth normals across hard edges up to ~100 degrees: generated FBX carries no
            // smoothing groups, so the default 60 degree split leaves faceted cloth/limbs.
            importer.importNormals = ModelImporterNormals.Calculate;
            importer.normalSmoothingAngle = 100f;
        }
    }
}
