// Import settings for the bundled third-party assets, applied automatically when
// Unity imports them (no manual Inspector steps):
//  * Quaternius FBX: Bake Axis Conversion on; characters and animation libraries as
//    Humanoid so every clip retargets onto every body; "_Loop" clips loop. Outfits are
//    Generic without an avatar: they are re-skinned onto the character's skeleton.
//  * Textures: normal maps, linear data maps (ORM/roughness), UI images as sprites,
//    mobile-friendly max sizes.
//  * Audio: short effects decompressed on load, mono.
using UnityEditor;
using UnityEngine;

namespace KelimeZirvesi.EditorTools
{
    public class KZAssetImport : AssetPostprocessor
    {
        const string Root = "Assets/KelimeZirvesi/";
        bool Ours => assetPath.StartsWith(Root);
        bool Under(string folder) => assetPath.StartsWith(Root + folder);

        bool Humanoid => Under("Art/ThirdParty/QuaterniusCharacters") || Under("Art/ThirdParty/QuaterniusAnimations");

        void OnPreprocessModel()
        {
            if (!Ours) return;
            var mi = (ModelImporter)assetImporter;
            if (assetPath.Contains("/Quaternius")) mi.bakeAxisConversion = true;
            if (Under("Art/ThirdParty/QuaterniusOutfits"))
            {
                // Outfit pieces are re-skinned onto the base character's skeleton (KZClimberBuilder),
                // so they need no avatar of their own. Some outfits (Male_Peasant) lack hand bones and
                // would fail Humanoid avatar creation.
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.importAnimation = false;
            }
            else if (Humanoid)
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = Under("Art/ThirdParty/QuaterniusAnimations");
            }
            else if (Under("Art/ThirdParty/KayKitAdventurers/Characters") || Under("Art/ThirdParty/KayKitAdventurers/Animations"))
            {
                // KayKit Rig_Medium: characters and animation files share one bone hierarchy
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.importAnimation = Under("Art/ThirdParty/KayKitAdventurers/Animations");
                mi.importCameras = false;
                mi.importLights = false;
            }
            else if (Under("Art/ThirdParty"))
            {
                // static props and vegetation
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.importCameras = false;
                mi.importLights = false;
            }
        }

        void OnPreprocessAnimation()
        {
            if (!Ours || !Under("Art/ThirdParty/QuaterniusAnimations")) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                bool loop = c.name.EndsWith("_Loop");
                c.loopTime = loop;
                c.loopPose = loop;
                // the climber is moved by code, so keep clips in place
                c.lockRootRotation = true;
                c.lockRootHeightY = false;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!Ours) return;
            var ti = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (Under("Art/ThirdParty/CartoonUI") || Under("Art/ThirdParty/GameIcons") || Under("Art/ThirdParty/WordTiles") || Under("Art/UI") || Under("Resources/UI"))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 512;
                return;
            }
            if (Under("Resources/Intro"))   // launch picture and scout, drawn close to 1:1
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = name == "Scout";
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 4096;
                return;
            }
            if (Under("Resources/Alpine"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = name == "Beam";
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = name == "Beam";
                ti.maxTextureSize = 2048;
                return;
            }
            if (Under("Resources/Tiles"))   // letter tile faces on the 3D tower: mipmapped, clamped
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 256;
                return;
            }
            if (Under("Art/ThirdParty/Skies"))
            {
                ti.mipmapEnabled = false;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                return;
            }
            if (name.Contains("Normal") || name.Contains("_nor_gl")) ti.textureType = TextureImporterType.NormalMap;
            else if (name.Contains("ORM") || name.Contains("Roughness") || name.Contains("_rough")) ti.sRGBTexture = false;
            ti.maxTextureSize = 1024;
        }

        void OnPreprocessAudio()
        {
            if (!Ours) return;
            var ai = (AudioImporter)assetImporter;
            ai.forceToMono = true;
            var s = ai.defaultSampleSettings;
            bool longClip = assetPath.Contains("ambient") || assetPath.Contains("loop") || assetPath.Contains("/Music/");
            s.loadType = longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            ai.defaultSampleSettings = s;
        }
    }
}
