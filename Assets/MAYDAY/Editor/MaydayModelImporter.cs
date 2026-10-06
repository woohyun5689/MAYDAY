using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mayday.Editor
{
    public sealed class MaydayModelImporter : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!MaydayManifest.IsScopedModel(assetPath)) return;
            bool prop;
            MaydayManifest manifest = MaydayManifest.FindForModel(assetPath, out prop);
            Configure((ModelImporter)assetImporter, manifest, prop);
        }

        internal static void Configure(ModelImporter importer, MaydayManifest manifest, bool prop)
        {
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.preserveHierarchy = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.importVisibility = false;
            importer.importBlendShapes = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.optimizeGameObjects = false;
            // Character skinning and the plane's aperture postprocessor both need
            // writable mesh data. Keep the imported mesh identity for prefab links.
            importer.isReadable = !prop && manifest != null;
            importer.importAnimation = !prop;
            importer.animationType = prop ? ModelImporterAnimationType.None : ModelImporterAnimationType.Generic;
            importer.avatarSetup = prop ? ModelImporterAvatarSetup.NoAvatar : ModelImporterAvatarSetup.CreateFromThisModel;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.resampleCurves = true;
            if (manifest == null || prop || manifest.clips.Length == 0) return;
            // Setup resolves motionNodeName after import. Loading the same FBX during its own
            // preprocess callback can recursively trigger an import, so do not do that here.
            ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
            if (defaults.Length == 0) return; // First import exposes TakeInfo on the next setup pass.
            importer.clipAnimations = manifest.clips.Select(spec => CreateClip(spec, defaults)).ToArray();
        }

        private static ModelImporterClipAnimation CreateClip(MaydayClipSpec spec, ModelImporterClipAnimation[] defaults)
        {
            string requested = string.IsNullOrEmpty(spec.takeName) ? spec.name : spec.takeName;
            ModelImporterClipAnimation source = defaults.FirstOrDefault(c => c.takeName == requested || c.name == requested);
            if (source == null)
                source = defaults.FirstOrDefault(c => c.takeName.EndsWith("|" + requested, StringComparison.Ordinal));
            if (source == null)
                throw new InvalidOperationException("MAYDAY: missing FBX take '" + requested + "'. Available: " +
                    string.Join(", ", defaults.Select(c => c.takeName)));
            return new ModelImporterClipAnimation
            {
                name = spec.name,
                takeName = source.takeName,
                firstFrame = spec.importLastFrame > spec.importFirstFrame ? spec.importFirstFrame : source.firstFrame,
                lastFrame = spec.importLastFrame > spec.importFirstFrame ? spec.importLastFrame : source.lastFrame,
                loopTime = spec.loop,
                // Authored endpoints already match. Loop-pose correction would alter exact contacts.
                loopPose = false,
                keepOriginalOrientation = true,
                keepOriginalPositionXZ = true,
                keepOriginalPositionY = true,
                lockRootRotation = false,
                lockRootPositionXZ = false,
                lockRootHeightY = false,
                wrapMode = spec.loop ? WrapMode.Loop : WrapMode.Once
            };
        }

    }
}
