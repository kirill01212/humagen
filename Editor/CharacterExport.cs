using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PapaNov.Humagen.Editor.Fbx")]

namespace PapaNov.Humagen.Editor
{
    /// <summary>Save a generated character as project assets.</summary>
    /// <remarks>
    /// <see cref="ExportPrefab"/> writes a prefab and one data asset holding the meshes,
    /// materials, generated textures and the Humanoid Avatar. It keeps the full
    /// Humagen shading. <see cref="ExportFbx"/> needs the Unity FBX Exporter
    /// package (com.unity.formats.fbx). It writes the skinned meshes, skeleton and
    /// material slots in the bind T-pose and configures the file as a Humanoid model.
    /// </remarks>
    public static class CharacterExport
    {
        // Registered by the optional PapaNov.Humagen.Editor.Fbx assembly.
        internal static Func<GameObject, string, string> FbxWriter;

        /// <summary>True when the FBX Exporter package is installed.</summary>
        public static bool FbxAvailable => FbxWriter != null;

        /// <summary>The Humagen joint names, in rig order.</summary>
        public static readonly string[] JointNames =
        {
            "Pelvis", "Spine", "Chest", "Neck", "Head", "ShoulderL", "ElbowL", "WristL", "ShoulderR", "ElbowR", "WristR",
            "HipL", "KneeL", "AnkleL", "HipR", "KneeR", "AnkleR",
            "FingersL", "TipsL", "FingersR", "TipsR",
            "ThumbProximalL", "ThumbIntermediateL", "ThumbDistalL",
            "IndexProximalL", "IndexIntermediateL", "IndexDistalL",
            "MiddleProximalL", "MiddleIntermediateL", "MiddleDistalL",
            "RingProximalL", "RingIntermediateL", "RingDistalL",
            "LittleProximalL", "LittleIntermediateL", "LittleDistalL",
            "ThumbProximalR", "ThumbIntermediateR", "ThumbDistalR",
            "IndexProximalR", "IndexIntermediateR", "IndexDistalR",
            "MiddleProximalR", "MiddleIntermediateR", "MiddleDistalR",
            "RingProximalR", "RingIntermediateR", "RingDistalR",
            "LittleProximalR", "LittleIntermediateR", "LittleDistalR"
        };

        static T WithFigure<T>(CharacterPreset preset, float armLift, Func<Figure, T> body)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var stand = new GameObject("Export");
            Figure figure = null;
            try
            {
                SceneManager.MoveGameObjectToScene(stand, scene);
                figure = preset.CreatePosed(armLift, stand.transform);
                return body(figure);
            }
            finally
            {
                figure?.Dispose();
                Object.DestroyImmediate(stand);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static string Normalize(string path, string extension)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Choose an asset path.");
            path = path.Replace('\\', '/');
            if (!path.StartsWith("Assets/", StringComparison.Ordinal))
                throw new ArgumentException("The export path must be inside the Assets folder: " + path);
            if (!path.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) path += extension;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            return path;
        }

        /// <summary>Save a prefab with skinned meshes, skeleton, materials and, when the
        /// Animation module is present, an Animator with the Humanoid Avatar.
        /// Meshes are compressed and made non-readable by default to save memory;
        /// pass keepMeshesReadable: true to keep them readable.</summary>
        /// <returns>The saved prefab asset.</returns>
        public static GameObject ExportPrefab(CharacterPreset preset, string prefabPath, float armLift = 0, bool keepMeshesReadable = false)
        {
            prefabPath = Normalize(prefabPath, ".prefab");
            string name = Path.GetFileNameWithoutExtension(prefabPath);
            string dataPath = Path.ChangeExtension(prefabPath, null) + " Data.asset";
            return WithFigure(preset, armLift, figure => {
#if HUMAGEN_ANIMATION
                // Configure the bridge on the live hierarchy first. Instantiation
                // remaps its serialized joints and renderers to the prefab copy.
                figure.AddAnimator();
#endif
                var copy = Object.Instantiate(figure.Root.gameObject);
                try
                {
                    copy.name = name;
                    copy.transform.SetParent(null, false);
                    copy.transform.localPosition = Vector3.zero;
                    copy.transform.localRotation = Quaternion.identity;
                    Object main = null;
                    var saved = new List<Object>();
#if HUMAGEN_ANIMATION
                    var avatar = Object.Instantiate(figure.BuildAvatar());
                    avatar.name = name + " Avatar";
                    main = avatar;
                    if (!copy.TryGetComponent<Animator>(out var animator)) animator = copy.AddComponent<Animator>();
                    animator.avatar = avatar;
                    animator.applyRootMotion = false;
#endif
                    var meshes = new Dictionary<Mesh, Mesh>();
                    var materials = new Dictionary<Material, Material>();
                    var textures = new Dictionary<Texture, Texture>();
                    foreach (var renderer in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (!renderer.sharedMesh || !renderer.enabled)
                        {
                            Object.DestroyImmediate(renderer.gameObject);
                            continue;
                        }
                        if (!meshes.TryGetValue(renderer.sharedMesh, out var mesh))
                        {
                            mesh = Object.Instantiate(renderer.sharedMesh);
                            mesh.name = name + " " + renderer.name;
                            MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low); // Low (16-bit) keeps procedural garment UVs and detail flags intact.
                            meshes[renderer.sharedMesh] = mesh;
                            saved.Add(mesh);
                        }
                        renderer.sharedMesh = mesh;
                        var shared = renderer.sharedMaterials;
                        for (int i = 0; i < shared.Length; i++)
                        {
                            if (!shared[i]) continue;
                            if (!materials.TryGetValue(shared[i], out var material))
                            {
                                material = new Material(shared[i]) { name = name + " " + shared[i].name };
                                foreach (string property in material.GetTexturePropertyNames())
                                {
                                    var texture = material.GetTexture(property);
                                    if (!texture || EditorUtility.IsPersistent(texture)) continue;
                                    if (!textures.TryGetValue(texture, out var stored))
                                    {
                                        if (!(texture is Texture2D) || !texture.isReadable)
                                            throw new InvalidOperationException("Cannot store generated texture " + texture.name);
                                        stored = Object.Instantiate(texture);
                                        stored.name = name + " " + property.TrimStart('_');
                                        textures[texture] = stored;
                                        saved.Add(stored);
                                    }
                                    material.SetTexture(property, stored);
                                }
                                materials[shared[i]] = material;
                                saved.Add(material);
                            }
                            shared[i] = material;
                        }
                        renderer.sharedMaterials = shared;
                    }
                    // The rigid hair mesh is a plain MeshRenderer under the
                    // Head bone. Store it with the same dictionaries.
                    foreach (var renderer in copy.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (!renderer.enabled ||
                            !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
                        {
                            Object.DestroyImmediate(renderer.gameObject);
                            continue;
                        }
                        if (!meshes.TryGetValue(filter.sharedMesh, out var mesh))
                        {
                            mesh = Object.Instantiate(filter.sharedMesh);
                            mesh.name = name + " " + renderer.name;
                            // The compact hair mesh (40 B/vertex, SNorm8/Float16/UNorm8) is already packed,
                            // so Unity leaves its m_MeshCompression as Off; UploadMeshData + m_IsReadable=false
                            // below still apply to every mesh in meshes.Values, hair included.
                            meshes[filter.sharedMesh] = mesh;
                            saved.Add(mesh);
                        }
                        filter.sharedMesh = mesh;
                        var shared = renderer.sharedMaterials;
                        for (int i = 0; i < shared.Length; i++)
                        {
                            if (!shared[i]) continue;
                            if (!materials.TryGetValue(shared[i], out var material))
                            {
                                material = new Material(shared[i]) { name = name + " " + shared[i].name };
                                foreach (string property in material.GetTexturePropertyNames())
                                {
                                    var texture = material.GetTexture(property);
                                    if (!texture || EditorUtility.IsPersistent(texture)) continue;
                                    if (!textures.TryGetValue(texture, out var stored))
                                    {
                                        if (!(texture is Texture2D) || !texture.isReadable)
                                            throw new InvalidOperationException("Cannot store generated texture " + texture.name);
                                        stored = Object.Instantiate(texture);
                                        stored.name = name + " " + property.TrimStart('_');
                                        textures[texture] = stored;
                                        saved.Add(stored);
                                    }
                                    material.SetTexture(property, stored);
                                }
                                materials[shared[i]] = material;
                                saved.Add(material);
                            }
                            shared[i] = material;
                        }
                        renderer.sharedMaterials = shared;
                    }
                    if (meshes.Count == 0) throw new InvalidOperationException("The character has no visible mesh.");
                    if (!main) { main = saved[0]; saved.RemoveAt(0); }
                    if (AssetDatabase.LoadMainAssetAtPath(dataPath)) AssetDatabase.DeleteAsset(dataPath);
                    AssetDatabase.CreateAsset(main, dataPath);
                    foreach (var item in saved) AssetDatabase.AddObjectToAsset(item, dataPath);
                    if (!keepMeshesReadable)
                    {
                        foreach (var mesh in meshes.Values)
                        {
                            mesh.UploadMeshData(true);
                            using (var so = new SerializedObject(mesh))
                            {
                                var prop = so.FindProperty("m_IsReadable");
                                if (prop != null && prop.boolValue)
                                {
                                    prop.boolValue = false;
                                    so.ApplyModifiedPropertiesWithoutUndo();
                                }
                            }
                        }
                    }
                    AssetDatabase.SaveAssets();
                    var prefab = PrefabUtility.SaveAsPrefabAsset(copy, prefabPath, out bool success);
                    if (!success || !prefab) throw new InvalidOperationException("Prefab save failed: " + prefabPath);
                    return prefab;
                }
                finally
                {
                    Object.DestroyImmediate(copy);
                }
            });
        }

        /// <summary>Write an FBX file in the bind T-pose and import it as a Humanoid model.</summary>
        /// <returns>The imported model.</returns>
        public static GameObject ExportFbx(CharacterPreset preset, string fbxPath)
        {
            if (FbxWriter == null)
                throw new InvalidOperationException("Install the FBX Exporter package (com.unity.formats.fbx) to export FBX files.");
            fbxPath = Normalize(fbxPath, ".fbx");
            WithFigure(preset, 0, figure => {
#if HUMAGEN_ANIMATION
                figure.ApplyBindPose();
#else
                throw new InvalidOperationException("FBX export needs the built-in Animation module.");
#endif
                var copy = Object.Instantiate(figure.Root.gameObject);
                try
                {
                    copy.name = Path.GetFileNameWithoutExtension(fbxPath);
                    copy.transform.SetParent(null, false);
                    copy.transform.localPosition = Vector3.zero;
                    copy.transform.localRotation = Quaternion.identity;
                    foreach (var animator in copy.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(animator);
                    foreach (var renderer in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (!renderer.sharedMesh || !renderer.enabled) Object.DestroyImmediate(renderer.gameObject);
                    foreach (var renderer in copy.GetComponentsInChildren<MeshRenderer>(true))
                        if (!renderer.enabled ||
                            !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
                            Object.DestroyImmediate(renderer.gameObject);
                    string written = FbxWriter(copy, Path.GetFullPath(fbxPath));
                    if (string.IsNullOrEmpty(written) || !File.Exists(fbxPath))
                        throw new InvalidOperationException("FBX export failed: " + fbxPath);
                }
                finally
                {
                    Object.DestroyImmediate(copy);
                }
                return 0;
            });
            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceSynchronousImport);
            ConfigureHumanoid(fbxPath);
            return AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        }

        /// <summary>Configure an exported Humagen FBX as a Humanoid model.</summary>
        public static Avatar ConfigureHumanoid(string modelPath)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath)
                ?? throw new ArgumentException("Not a model: " + modelPath);
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.optimizeGameObjects = false;
            importer.importBlendShapes = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.SaveAndReimport();

            // The file stores the bind T-pose. Read it back as the Humanoid skeleton.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var transforms = model.GetComponentsInChildren<Transform>(true);
            var skeleton = new List<SkeletonBone>();
            var found = new Dictionary<string, Transform>();
            foreach (var t in transforms)
            {
                skeleton.Add(new SkeletonBone {
                    name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
                });
                if (Array.IndexOf(JointNames, t.name) >= 0)
                {
                    if (found.ContainsKey(t.name)) throw new InvalidOperationException("Duplicate joint " + t.name);
                    found[t.name] = t;
                }
            }
            var human = new List<HumanBone>();
            for (int i = 0; i < JointNames.Length; i++)
            {
                string mapped = HumanName(i);
                if (mapped == null) continue;
                if (!found.ContainsKey(JointNames[i])) throw new InvalidOperationException("Missing joint " + JointNames[i]);
                var bone = new HumanBone { boneName = JointNames[i], humanName = mapped };
                bone.limit.useDefaultValues = true;
                human.Add(bone);
            }
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = new HumanDescription {
                human = human.ToArray(), skeleton = skeleton.ToArray(),
                upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f,
                armStretch = .05f, legStretch = .05f, feetSpacing = 0, hasTranslationDoF = false
            };
            importer.SaveAndReimport();
            var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(modelPath);
            foreach (var item in AssetDatabase.LoadAllAssetsAtPath(modelPath))
                if (item is Avatar a) avatar = a;
            if (!avatar || !avatar.isValid || !avatar.isHuman)
                throw new InvalidOperationException("The imported model is not a valid Humanoid: " + modelPath);
            return avatar;
        }

        static string HumanName(int i)
        {
#if HUMAGEN_ANIMATION
            return Figure.HumanBones[i];
#else
            return null;
#endif
        }
    }
}
