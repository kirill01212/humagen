using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PapaNov.Humagen.Editor
{
    // No objects are added to the user's hierarchy. The preview scene owns
    // the camera and backdrop. The fitted meshes belong to the live Figure.
    internal sealed class CharacterPreview : IDisposable
    {
        Scene scene;
        Camera camera;
        Transform stand;
        Mesh sweep;
        Material background;
        Figure figure;
        RenderTexture target;
        RenderPipelineAsset pipeline;
        CharacterPreset fitted;
        string rendered;
        float lastLift, lastRotation;
        bool lastCloseUp, redraw;
        CharacterFit fit;
        CharacterPreset requested;
        string requestedJson;
        float requestedLift;

        internal bool IsFitting => fit != null;
        internal Texture LastFrame => target;

        void Initialize()
        {
            scene = EditorSceneManager.NewPreviewScene();
            var rig = EditorUtility.CreateGameObjectWithHideFlags("Studio", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(rig, scene);
            stand = rig.transform;
            var lens = EditorUtility.CreateGameObjectWithHideFlags("Lens", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(lens, scene);
            camera = lens.AddComponent<Camera>();
            camera.enabled = false;
            camera.scene = scene;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.88f, .88f, .86f);
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 20;

            var shader = Shader.Find("Humagen/Studio Backdrop");
            if (!shader || !shader.isSupported) return;
            background = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            background.SetVector("_Centres", Vector4.zero);
            background.SetFloat("_Selected", 0);
            background.SetFloat("_Group", 0);
            sweep = new Mesh {
                hideFlags = HideFlags.HideAndDontSave,
                vertices = new[] { new Vector3(-1,-1), new Vector3(-1,3), new Vector3(3,-1) },
                triangles = new[] { 0,1,2 },
                bounds = new Bounds(Vector3.zero, Vector3.one * 100)
            };
            rig.AddComponent<MeshFilter>().sharedMesh = sweep;
            var backdrop = rig.AddComponent<MeshRenderer>();
            backdrop.sharedMaterial = background;
            backdrop.shadowCastingMode = ShadowCastingMode.Off;
            backdrop.receiveShadows = false;
        }

        void Resize(int width, int height)
        {
            if (target)
            {
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
            }
            var spec = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) {
                msaaSamples = 4
            };
            spec.msaaSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(spec);
            target = new RenderTexture(spec) { hideFlags = HideFlags.HideAndDontSave };
            if (!target.Create()) throw new InvalidOperationException("Cannot allocate the preview texture.");
            camera.targetTexture = target;
            camera.aspect = (float)width / height;
        }

        // Run once per editor update. An intervening edit (including Undo)
        // can make this candidate obsolete. Repaint will request only the
        // most recent settings, leaving the displayed figure intact.
        internal bool Advance(string json, float lift)
        {
            if (fit == null) return false;
            try
            {
                if (requestedJson == json && requestedLift == lift)
                {
                    if (!fit.Step()) return false;
                    var previous = figure;
                    figure = fit.Take();
                    rendered = requestedJson;
                    fitted = requested;
                    lastLift = requestedLift;
                    redraw = true;
                    previous?.Dispose();
                }
                else if (fit.IsComputing) return false;
            }
            catch
            {
                Cancel();
                throw;
            }
            Cancel();
            return true;
        }

        void Cancel()
        {
            fit?.Dispose();
            fit = null;
            requestedJson = null;
            requested = default;
        }

        void Request(string json, float lift)
        {
            var preset = CharacterPreset.FromJson(json);
            if (figure == null || !figure.Root)
            {
                // The first frame has no previous image to display.
                figure?.Dispose();
                figure = preset.CreatePosed(lift, stand);
            }
            else if ((lastLift == lift || preset.outfit.Length == 0) &&
                     preset.TryUpdateFace(figure, fitted))
            {
                if (lastLift != lift)
                {
                    // The permanent base has no garment solver.
                    figure.Root.localRotation = Quaternion.identity;
                    figure.Pose(lift);
                }
            }
            else
            {
                fit = preset.BeginFit(lift, stand);
                requested = preset;
                requestedJson = json;
                requestedLift = lift;
                return;
            }
            rendered = json;
            fitted = preset;
            lastLift = lift;
            redraw = true;
        }

        internal Texture Render(Rect area, string json, float lift, float rotation, bool closeUp)
        {
            if (!scene.IsValid()) Initialize();
            float density = Mathf.Min(EditorGUIUtility.pixelsPerPoint, 2048f / Mathf.Max(area.width, area.height));
            int width = Mathf.Max(1, Mathf.RoundToInt(area.width * density));
            int height = Mathf.Max(1, Mathf.RoundToInt(area.height * density));
            bool resize = !target || !target.IsCreated() || width != target.width || height != target.height;
            if (!IsFitting && (figure == null || !figure.Root || rendered != json || lastLift != lift))
                Request(json, lift);
            if (!redraw && !resize && lastRotation == rotation &&
                lastCloseUp == closeUp && pipeline == GraphicsSettings.currentRenderPipeline)
                return target;

            figure.Root.localRotation = Quaternion.Euler(0, rotation, 0);
            if (resize) Resize(width, height);

            float h = figure.Rig.Dims.Height;
            float span = closeUp ? .47f : h * (1.20f + .29f * lastLift);
            float reach = Mathf.Sin((9 + 149 * lastLift) * Mathf.Deg2Rad);
            float breadth = closeUp ? .31f : h * (.44f + .72f * reach);
            span = Mathf.Max(span, breadth / camera.aspect);
            float y = closeUp ? h - .17f : h * (.51f + .137f * lastLift);
            float distance = closeUp ? 1.9f : 6.25f;
            camera.fieldOfView = 2 * Mathf.Atan(.5f * span / distance) * Mathf.Rad2Deg;
            camera.transform.SetPositionAndRotation(new Vector3(0, y, distance), Quaternion.Euler(0, 180, 0));

            pipeline = GraphicsSettings.currentRenderPipeline;
            // Use the game-camera resolve path for URP's multisampled target.
            // Camera.scene still restricts culling to this private preview scene.
            camera.cameraType = pipeline ? CameraType.Game : CameraType.Preview;
            var previous = RenderTexture.active;
            bool previousWrite = GL.sRGBWrite;
            // The preview scene has no lights. Render it with the studio preset.
            var lighting = CharacterLighting.Mode;
            CharacterLighting.Mode = CharacterLightingMode.Studio;
            try
            {
                if (pipeline)
                {
                    var request = new RenderPipeline.StandardRequest { destination = target };
                    if (!RenderPipeline.SupportsRenderRequest(camera, request))
                        throw new NotSupportedException("Use Built-in or URP for the studio preview.");
                    RenderPipeline.SubmitRenderRequest(camera, request);
                }
                else camera.Render();
            }
            finally
            {
                CharacterLighting.Mode = lighting;
                RenderTexture.active = previous;
                GL.sRGBWrite = previousWrite;
            }
            redraw = false;
            lastRotation = rotation;
            lastCloseUp = closeUp;
            return target;
        }

        public void Dispose()
        {
            Cancel();
            figure?.Dispose();
            figure = null;
            if (camera) camera.targetTexture = null;
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            if (target) Object.DestroyImmediate(target);
            if (sweep) Object.DestroyImmediate(sweep);
            if (background) Object.DestroyImmediate(background);
        }
    }
}
