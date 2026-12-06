using UnityEditor;
using UnityEngine;

namespace UcYurdu.EditorTools
{
    // Import settings for the CC0 characters (Quaternius) and nature props/textures (Poly Haven).
    public class ImportRules : AssetPostprocessor
    {
        bool IsChar => assetPath.Contains("/Art/Anim/") || assetPath.Contains("_FullBody");

        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/UcYurdu/Art/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.bakeAxisConversion = true;
            mi.isReadable = assetPath.Contains("/Art/Characters/");
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            if (IsChar)
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = assetPath.Contains("/Art/Anim/");
            }
            else if (assetPath.Contains("/Art/Characters/"))
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.importAnimation = false;
            }
            else
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.meshCompression = ModelImporterMeshCompression.Medium;
                mi.importCameras = false; mi.importLights = false;
            }
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.Contains("/Art/Anim/")) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                bool loop = clips[i].name.Contains("_Loop") || clips[i].name.EndsWith("Idle");
                clips[i].loopTime = loop;
                clips[i].lockRootRotation = true;
                clips[i].lockRootHeightY = true;
                clips[i].lockRootPositionXZ = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/UcYurdu/")) return;
            var ti = (TextureImporter)assetImporter;
            string p = assetPath.ToLowerInvariant();
            if (p.Contains("_nor") || p.Contains("_normal")) ti.textureType = TextureImporterType.NormalMap;
            ti.maxTextureSize = p.Contains("/generated/ground") ? 2048 : (p.Contains("/ui/") ? 256 : 512);
            if (p.Contains("_diffa")) ti.alphaIsTransparency = true;
            if (p.Contains("/ui/ui_")) { ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false; ti.alphaIsTransparency = true; if (p.Contains("ui_round")) ti.spriteBorder = new Vector4(24, 24, 24, 24); }
            if (p.Contains("/generated/fx_") || p.Contains("/generated/pad")) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; }
        }
    }
}
