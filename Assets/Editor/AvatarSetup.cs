using System.IO;
using System.Linq;
using HoldEm;
using UnityEditor;
using UnityEngine;

/// <summary>Imports the Microsoft Rocketbox files and makes one ready-to-seat prefab per opponent.</summary>
public sealed class AvatarSetup : AssetPostprocessor
{
    private const string Root = "Assets/Avatars/";

    // Ada, Boris, Cleo, Dmitri, Edna: model, texture prefix, gender of the sitting animations.
    private static readonly (string model, string skin, string gender)[] Seats =
    {
        ("Female_Adult_01", "f001", "f"), ("Male_Adult_01", "m002", "m"), ("Female_Adult_05", "f005", "f"),
        ("Male_Adult_08", "m014", "m"), ("Female_Adult_11", "f011", "f")
    };

    private void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Root))
            return;
        var model = (ModelImporter)assetImporter;
        model.animationType = ModelImporterAnimationType.Human;
        model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        model.importAnimation = assetPath.StartsWith(Root + "Animations/");
        model.importCameras = false;
        model.importLights = false;
    }

    private void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Root + "Animations/"))
            return;
        var model = (ModelImporter)assetImporter;
        ModelImporterClipAnimation[] clips = model.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.loopTime = true;
            clip.loopPose = true;
            clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
            clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
        }
        model.clipAnimations = clips;
    }

    private void OnPreprocessTexture()
    {
        if (assetPath.StartsWith(Root))
            ((TextureImporter)assetImporter).maxTextureSize = 1024;
    }

    [MenuItem("Tools/Rebuild avatar prefabs")]
    public static void Build()
    {
        AssetDatabase.Refresh();
        Directory.CreateDirectory(Root + "Materials");
        for (int i = 0; i < Seats.Length; i++)
        {
            var (modelName, skin, gender) = Seats[i];
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Models/" + modelName + ".fbx");
            var person = (GameObject)PrefabUtility.InstantiatePrefab(source);

            foreach (Renderer renderer in person.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => Skin(skin,
                    m.name.ToLower().Contains("opacity") ? "opacity" : m.name.ToLower().Contains("head") ? "head" : "body")).ToArray();
            }

            var idle = person.AddComponent<AvatarIdle>();
            idle.clips = new[] { "neutral_01", "look_around" }.Select(c =>
                AssetDatabase.LoadAllAssetsAtPath($"{Root}Animations/{gender}_sit_table_idle_{c}.max.fbx")
                    .OfType<AnimationClip>().First(a => !a.name.StartsWith("__preview"))).ToArray();

            Animator animator = person.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Measure the resting pose, for seating them at the table.
            idle.clips[0].SampleAnimation(person, 0f);
            Vector3 At(HumanBodyBones bone) => animator.GetBoneTransform(bone).position;
            idle.hands = (At(HumanBodyBones.LeftHand) + At(HumanBodyBones.RightHand)) * 0.5f;
            idle.hips = At(HumanBodyBones.Hips);

            PrefabUtility.SaveAsPrefabAsset(person, "Assets/Resources/Avatars/Player" + (i + 1) + ".prefab");
            Object.DestroyImmediate(person);
        }
        AssetDatabase.SaveAssets();
    }

    private static Material Skin(string prefix, string part)
    {
        string path = Root + "Materials/" + prefix + "_" + part + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/" + prefix + "_" + part + "_color.png");
        material.SetFloat("_Glossiness", 0.12f);
        if (part == "opacity") // hair and lashes: cut out what the texture leaves clear
        {
            material.SetFloat("_Mode", 1);
            material.SetFloat("_Cutoff", 0.35f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = 2450;
        }
        EditorUtility.SetDirty(material);
        return material;
    }
}
