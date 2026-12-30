using System;
using System.IO;
using UnityEditor;

namespace RiseOfTheBoxes.Monolith.EditorTools
{
    /// <summary>
    /// Import settings of the Monolith models, applied on every import. Only the files of the Models folder below are touched.
    /// The models carry their look in the vertices: COLOR (albedo + baked sky visibility), UV0 and UV1 (roughness, glow, sway, local
    /// coordinates). Losing one of them in the import would break the shaders without any error, so nothing is left to the defaults.
    /// </summary>
    public sealed class MonolithModelPostprocessor : AssetPostprocessor
    {
        public const string ModelsFolder = "Assets/_Project/Art/Monolith/Models/";

        // The Particle System Renderer reads the vertices of its mesh on the CPU: this small chip is the only readable model.
        private const string ParticleMesh = "Mark_Chip";

        // Raise it whenever the settings below change: Unity then imports the models again.
        public override uint GetVersion() => 1;

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelsFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (ModelImporter)assetImporter;

            // Size and axes: the files are in metres (UnitScaleFactor 100) and already Y up, so the root keeps scale 1 and no rotation.
            importer.globalScale = 1f;
            importer.useFileUnits = true;
            importer.useFileScale = true;
            importer.bakeAxisConversion = false;
            importer.preserveHierarchy = false;

            // Only the mesh.
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.importBlendShapes = false;
            importer.importConstraints = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.addCollider = false;

            // Vertices exactly as they were exported.
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.importVertexColors = true;
            importer.importUVs = ModelImporterUVs.UV0 | ModelImporterUVs.UV1;
            importer.swapUVChannels = false;
            importer.generateSecondaryUV = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.weldVertices = true;
            importer.keepQuads = false;
            importer.indexFormat = ModelImporterIndexFormat.Auto;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
            importer.generateMeshLods = false;
            importer.isReadable = Path.GetFileNameWithoutExtension(assetPath) == ParticleMesh;
        }
    }
}
