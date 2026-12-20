using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace HoverHere.RotorBlur
{
    public struct RotorBlurFadeParameters
    {
        public float BladeSpreadDeg;
        public float BladeSpreading;
        public float BladeSigma;
        public float BladeTransparency;

        public float HubSpreadDeg;
        public float HubSpreading;
        public float HubSigma;
        public float HubTransparency;
    }

    [DisallowMultipleComponent]
    public class RotorBlurController : MonoBehaviour
    {
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int DepthTexId = Shader.PropertyToID("_DepthTex");
        private static readonly int SampleMatrixId = Shader.PropertyToID("_ProjectionMatrix_times_WorldToCameraMatrix_times_ObjectToWorld");
        private static readonly int SampleMatrixInvId = Shader.PropertyToID("_ProjectionMatrix_times_WorldToCameraMatrix_times_ObjectToWorld_inverse");
        private static readonly int SpreadingId = Shader.PropertyToID("_spreading");
        private static readonly int SigmaId = Shader.PropertyToID("_sigma");

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SpecularHighlightsId = Shader.PropertyToID("_SpecularHighlights");
        private static readonly int EnvironmentReflectionsId = Shader.PropertyToID("_EnvironmentReflections");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        // HoverHere/URPRotorBlur shader properties
        private static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
        private static readonly int SpecIntensityId = Shader.PropertyToID("_SpecIntensity");
        private static readonly int SpecSharpnessId = Shader.PropertyToID("_SpecSharpness");
        private static readonly int SpecThresholdId = Shader.PropertyToID("_SpecThreshold");
        private static readonly int DiffuseStrengthId = Shader.PropertyToID("_DiffuseStrength");
        private static readonly int AmbientStrengthId = Shader.PropertyToID("_AmbientStrength");
        private static readonly int EnvReflectionIntensityId = Shader.PropertyToID("_EnvReflectionIntensity");

        // low rpm materials
        private static readonly int AlphaClip = Shader.PropertyToID("_AlphaClip");
        private static readonly int RotorFadeId = Shader.PropertyToID("_RotorFade");
        private static readonly int DitherAlphaID = Shader.PropertyToID("_DitherAlpha");
        private const string TextureTransformKeyword = "_TEXTURE_TRANSFORM_ON";
        private static readonly int TextureTransformToggle = Shader.PropertyToID("_TEXTURE_TRANSFORM");

        private struct MaterialOverrideConfigBlade
        {
            public bool OverrideBaseColor;
            public Color BaseColor;
            public bool OverrideSpecColor;
            public Color SpecColor;
            public bool OverrideSpecIntensity;
            public float SpecIntensity;
            public bool OverrideSpecSharpness;
            public float SpecSharpness;
            public bool OverrideSpecThreshold;
            public float SpecThreshold;
            public bool OverrideSmoothness;
            public float Smoothness;
            public bool OverrideDiffuseStrength;
            public float DiffuseStrength;
            public bool OverrideAmbientStrength;
            public float AmbientStrength;
            public bool OverrideEnvReflectionIntensity;
            public float EnvReflectionIntensity;
            public float Transparency;
        }

        private struct MaterialOverrideConfigHub
        {
            public bool OverrideBaseColor;
            public Color BaseColor;
            public bool OverrideMetallic;
            public float Metallic;
            public bool OverrideSmoothness;
            public float Smoothness;
            public bool SpecularHighlights;
            public bool EnvironmentReflections;
            public float Transparency;
        }

        [Header("Mainrotor_Blur Child Names")]
        [SerializeField] private string bladeName = "Rotor_Blade";
        [SerializeField] private string bladeBoundName = "Rotor_Blade_Bound";
        [SerializeField] private string hubName = "Rotor_Hub";
        [SerializeField] private string hubBoundName = "Rotor_Hub_Bound";

        [Header("Low-RPM Geometry")]
        [Tooltip("Non-blurred rotor objects visible at low RPM.")]
        [SerializeField] private List<GameObject> lowRpmObjects = new List<GameObject>();
        [Tooltip("RPM threshold below which Low-RPM Geometry is shown and blur bounds are hidden.")]
        [Min(0f)] [SerializeField] private float lowRpmGeometryThreshold = 50f;

        /// <summary>RPM below which the Low-RPM Geometry is shown (set per rotor from the helicopter parameters).</summary>
        public float LowRpmGeometryThreshold
        {
            get => lowRpmGeometryThreshold;
            set => lowRpmGeometryThreshold = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Replaces the Low-RPM Geometry of the inspector at runtime (helicopter packs). Before the first activation only the list is
        /// set; an initialized controller gives the previous objects their materials back and prepares the new ones.
        /// </summary>
        public void SetLowRpmObjects(IEnumerable<GameObject> objects)
        {
            ReleaseLowRpmMaterials();
            foreach (GameObject obj in lowRpmObjects)
            {
                if (obj != null)
                    obj.SetActive(true);
            }

            lowRpmObjects = new List<GameObject>(objects);
            if (_initialized)
                InitializeLowRpmMaterials();
        }

        [Header("Low-RPM Dither Material")]
        [SerializeField] private Material lowRpmDitherMaterial;

        [Header("Bound Blur Material (Mat_RotorBlur)")]
        [Tooltip("Material using Custom/Bound_Hub_RotationBlurShader_URP (e.g. Mat_RotorBlur).")]
        [SerializeField] private Material boundRotorBladesBlurMaterial;
        [SerializeField] private Material sourceRotorBladesBlurMaterial;
        [SerializeField] private int bladeBoundSortingOrder = 0;
        [SerializeField] private Material boundRotorHubBlurMaterial;
        [SerializeField] private Material sourceRotorHubBlurMaterial;
        [SerializeField] private int hubBoundSortingOrder = 1;

        [Header("Layers & RenderTexture Sizes")]
        [SerializeField] private string captureLayerName = "RotorCapture";
        [Min(16)] [SerializeField] private int bladeTextureSize = 4096;
        [Min(16)] [SerializeField] private int hubTextureSize = 2048;
        [SerializeField] private RenderTextureFormat colorRTFormat = RenderTextureFormat.ARGBHalf;
        [SerializeField] private bool renderDepth = true;
        [SerializeField] private bool controlClipping = true;
        [SerializeField] private float clippingDivisor = 1.4f;

        [Header("Capture Shadows")]
        [Tooltip("Rotor instances receive shadows from scene casters. Needs a dedicated URP renderer (see Capture Renderer Index).")]
        [SerializeField] private bool receiveSceneShadows = true;
        [Tooltip("Index in the URP asset's Renderer list of a renderer whose Opaque, Transparent and Prepass Layer Masks contain only the capture layer.")]
        [Min(0)] [SerializeField] private int captureRendererIndex = 1;
        [Tooltip("Layers culled by the capture camera as shadow casters. Must include the layer of the main directional light.")]
        [SerializeField] private LayerMask shadowCasterLayers = 1; // Default

        [Header("Bound Deformation (BlurBoundaryGeometryDeform)")]
        [SerializeField] private float innerBoreRadius = 0.5f;
        [SerializeField] private float deformationChangeThreshold = 0.01f;

        [Header("Rotor Flight Parameters")]
        public float rotor_rotation_angle_phi = 0f;
        public float rpm = 550f;
        public float flap_A_deg = 0f;
        public float flap_B_deg = 0f;
        public float cone_angle_deg = 0f;
        public float blade_angle_deg = 8f;
        public bool automaticSpreading = false;

        [Header("RPM Fade Control")]
        [Min(0f)] public float rpmFadeStart = 150f;
        [Min(0f)] public float rpmFadeEnd = 500f;

        [Header("RPM Fade Initial Values (At/Below rpmFadeStart)")]
        [Range(0f, 360f)] public float initialBladeSpreadDeg = 30f;
        [Range(0f, 360f)] public float initialBladeSpreading = 30f;
        [Range(0.01f, 2f)] public float initialBladeSigma = 0.35f;
        [Range(0f, 1f)] public float initialBladeTransparency = 0.95f;

        [Range(0f, 360f)] public float initialHubSpreadDeg = 30f;
        [Range(0f, 360f)] public float initialHubSpreading = 30f;
        [Range(0.01f, 2f)] public float initialHubSigma = 0.35f;
        [Range(0f, 1f)] public float initialHubTransparency = 0.95f;

        [Header("Blade Capture & Blur Parameters (Fine-Tuned Target Values)")]
        [Range(2, 12)] public int bladeCount = 2;
        [Range(1, 128)] public int bladeSpreadSamples = 81;
        [Range(0f, 360f)] public float bladeSpreadDeg = 178f;
        [Range(0f, 360f)] public float bladeSpreading = 23f;
        [Range(0.01f, 2f)] public float bladeSigma = 0.245f;

        [Header("Blade Material Overrides (URPRotorBlur)")]
        public bool overrideBladeBaseColor = true;
        public Color bladeBaseColorOverride = new Color(0.8679245f, 0.8679245f, 0.8679245f, 1f);
        public bool overrideBladeSpecColor = true;
        public Color bladeSpecColorOverride = new Color(0.1254902f, 0.1254902f, 0.1254902f, 1f);
        public bool overrideBladeSpecIntensity = true;
        [Range(0f, 5000f)] public float bladeSpecIntensityOverride = 2500f;
        public bool overrideBladeSpecSharpness = true;
        [Range(1f, 100000f)] public float bladeSpecSharpnessOverride = 25000f;
        public bool overrideBladeSpecThreshold = true;
        [Range(0f, 100f)] public float bladeSpecThresholdOverride = 50f;
        public bool overrideBladeSmoothness = true;
        [Range(0.05f, 2.0f)] public float bladeSmoothnessOverride = 1.0f;
        public bool overrideBladeDiffuseStrength = true;
        [Range(0f, 10f)] public float bladeDiffuseStrengthOverride = 3f;
        public bool overrideBladeAmbientStrength = true;
        [Range(0f, 1f)] public float bladeAmbientStrengthOverride = 0.4f;
        public bool overrideBladeEnvReflectionIntensity = true;
        [Range(0f, 0.1f)] public float bladeEnvReflectionIntensityOverride = 0.0f;
        /// <summary>0 = opaque, 1 = transparent (applied to source/instanced materials).</summary>
        [Range(0f, 1f)] public float bladeTransparency = 0.973f;

        [Header("Hub Capture & Blur Parameters (Fine-Tuned Target Values)")]
        [Range(1, 12)] public int hubCount = 1;
        [Range(1, 128)] public int hubSpreadSamples = 27;
        [Range(0f, 360f)] public float hubSpreadDeg = 174f;
        [Range(0f, 360f)] public float hubSpreading = 31f;
        [Range(0.01f, 2f)] public float hubSigma = 0.385f;

        [Header("Hub Material Overrides (URP/Lit)")]
        public bool overrideHubBaseColor = true;
        public Color hubBaseColorOverride = new Color(0.38993704f, 0.38993704f, 0.38993704f, 1f);
        public bool overrideHubMetallic = true;
        [Range(0f, 1f)] public float hubMetallicOverride = 1.0f;
        public bool overrideHubSmoothness = true;
        [Range(0f, 1f)] public float hubSmoothnessOverride = 0.5f;
        public bool hubSpecularHighlights = true;
        public bool hubEnvironmentReflections = true;
        /// <summary>0 = opaque, 1 = transparent (applied to source/instanced materials).</summary>
        [Range(0f, 1f)] public float hubTransparency = 0.96f;

        [Header("Test / Diagnostics")]
        [SerializeField] private bool bypassDepthTexture = false;
        [SerializeField] private bool logProjectionDebug = false;
        [Min(0.1f)] [SerializeField] private float diagnosticLogIntervalSec = 2.0f;
        [SerializeField] private bool showColorRtPreview = false;

        private sealed class SubSystemState
        {
            public string Label;
            public Transform SourceTransform;
            public Transform BoundTransform;
            public Mesh SourceMesh;
            public Mesh BoundMesh;
            public Renderer SourceRenderer;
            public Renderer BoundRenderer;

            public Material[] SourceRuntimeMats;
            public Material BoundRuntimeMat;

            public RenderTexture ColorRT;
            public RenderTexture DepthRT;
            public int AllocatedSize;
            public Matrix4x4[] Matrices;

            public int PreviewInstanceCount;
        }

        private static Camera _sharedCaptureCam;
        private static int _captureLayer = -1;
        private static readonly List<RotorBlurController> _activeControllers = new List<RotorBlurController>();

        private readonly SubSystemState _blade = new SubSystemState { Label = "Blade" };
        private readonly SubSystemState _hub = new SubSystemState { Label = "Hub" };

        private Mesh _runtimeBladeBoundMesh;
        private Vector3[] _baseBladeBoundVerts;
        private Vector3[] _deformedBladeBoundVerts;
        private float[] _bladeEdgeWeights;
        private float _maxBladeRadialDist;

        private float _lastCone = float.NaN;
        private float _lastBladeAngle = float.NaN;
        private float _lastFlapA = float.NaN;
        private float _lastFlapB = float.NaN;

        private float _nextDiagLogTime;
        private bool _initialized;
        private bool _useCaptureRenderer;

        private sealed class LowRpmRendererState
        {
            public Renderer Renderer;
            public Material[] OriginalMaterials;
            public Material[] RuntimeMaterials;
            public bool UsingRuntimeMaterials;
        }

        private readonly List<LowRpmRendererState> _lowRpmRendererStates = new List<LowRpmRendererState>();

        public RotorBlurFadeParameters GetTargetFadeParameters() => new RotorBlurFadeParameters
        {
            BladeSpreadDeg = bladeSpreadDeg,
            BladeSpreading = bladeSpreading,
            BladeSigma = bladeSigma,
            BladeTransparency = bladeTransparency,
            HubSpreadDeg = hubSpreadDeg,
            HubSpreading = hubSpreading,
            HubSigma = hubSigma,
            HubTransparency = hubTransparency
        };

        public RotorBlurFadeParameters GetInitialFadeParameters() => new RotorBlurFadeParameters
        {
            BladeSpreadDeg = initialBladeSpreadDeg,
            BladeSpreading = initialBladeSpreading,
            BladeSigma = initialBladeSigma,
            BladeTransparency = initialBladeTransparency,
            HubSpreadDeg = initialHubSpreadDeg,
            HubSpreading = initialHubSpreading,
            HubSigma = initialHubSigma,
            HubTransparency = initialHubTransparency
        };

        private void LogPBRGraphProperties(Material mat)
        {
            if (mat == null)
                return;

            Debug.Log($"--- PBRGraph Diagnostic: {mat.name} ---");
            Debug.Log($"Shader: {mat.shader.name}");

            string[] floatProperties =
            {
                "_Surface",
                "_AlphaClip",
                "_Cutoff",
                "_AlphaCutoff",
                "_Blend",
                "_Metallic",
                "_Smoothness"
            };

            foreach (string property in floatProperties)
            {
                if (mat.HasProperty(property))
                {
                    Debug.Log($"{property} = {mat.GetFloat(property)}");
                }
            }

            string[] colorProperties =
            {
                "_BaseColor",
                "_Color"
            };

            foreach (string property in colorProperties)
            {
                if (mat.HasProperty(property))
                {
                    Debug.Log($"{property} = {mat.GetColor(property)}");
                }
            }

            string[] textureProperties =
            {
                "_BaseMap",
                "_MainTex",
                "baseColorTexture"
            };

            foreach (string property in textureProperties)
            {
                if (mat.HasProperty(property))
                {
                    Debug.Log($"{property} = {mat.GetTexture(property)}");
                }
            }

            Debug.Log($"Render Queue: {mat.renderQueue}");
        }

        // ############################################################################
        /// <summary>
        /// Step-method approximates a step function with a cubic polynominal
        /// </summary>
        // ############################################################################
        public static float Step(float x, float x0, float h0, float x1, float h1)
        {
            if (x <= x0)
            {
                return h0;
            }
            else
            {
                if (x0 < x && x < x1)
                {
                    float a = (x - x0) / (x1 - x0);
                    return h0 + (h1 - h0) * a * a * (3 - (2 * a));
                }
                else
                {
                    return h1;
                }
            }
        }
        // ############################################################################

        // ############################################################################
        /// <summary>
        /// Two steps-method approximates two steps function with cubic polynominal
        /// </summary>
        // ############################################################################
        public static float Step(float x, float x0, float h0, float x1, float h1, float x2, float x3, float h3)
        {
            return Step(x, x0, h0, x1, h1) * Step(x, x2, 1.0f, x3, h3 / h1);
        }
        // ############################################################################

#if UNITY_EDITOR
        private void RenderInstancesToSceneView(SubSystemState state)
        {
            if (!_initialized ||
                state.SourceMesh == null ||
                state.SourceRuntimeMats == null ||
                state.PreviewInstanceCount <= 0)
                return;

            foreach (SceneView sceneView in SceneView.sceneViews)
            {
                if (sceneView == null || sceneView.camera == null)
                    continue;

                Camera sceneCamera = sceneView.camera;

                // Use the controller's layer, not RotorCapture.
                int sceneLayer = gameObject.layer;

                if ((sceneCamera.cullingMask & (1 << sceneLayer)) == 0)
                    continue;

                int subMeshCount = state.SourceMesh.subMeshCount;

                for (int sub = 0; sub < subMeshCount; sub++)
                {
                    Material mat = state.SourceRuntimeMats[
                        Mathf.Min(sub, state.SourceRuntimeMats.Length - 1)
                    ];

                    if (mat == null)
                        continue;

                    var rp = new RenderParams(mat)
                    {
                        camera = sceneCamera,
                        layer = sceneLayer,
                        worldBounds = state.SourceRenderer.bounds,
                        shadowCastingMode = ShadowCastingMode.On,
                        receiveShadows = true
                    };

                    Graphics.RenderMeshInstanced(
                        rp,
                        state.SourceMesh,
                        sub,
                        state.Matrices,
                        state.PreviewInstanceCount
                    );
                }
            }
        }
#endif

        private void OnGUI()
        {
            if (!showColorRtPreview)
            {
                return;
            }

            const int previewSize = 256;
            int y = 10;

            if (_blade.ColorRT != null)
            {
                float bladeAlpha = (_blade.SourceRuntimeMats != null && _blade.SourceRuntimeMats.Length > 0 && _blade.SourceRuntimeMats[0] != null)
                    ? _blade.SourceRuntimeMats[0].GetColor(BaseColorId).a
                    : -1f;
                GUI.Label(new Rect(10, y, 260, 20), $"Blade RT (a={bladeAlpha:F2})");
                GUI.DrawTexture(new Rect(10, y + 20, previewSize, previewSize), _blade.ColorRT, ScaleMode.ScaleToFit, alphaBlend: true);
                y += previewSize + 30;
            }

            if (_hub.ColorRT != null)
            {
                float hubAlpha = (_hub.SourceRuntimeMats != null && _hub.SourceRuntimeMats.Length > 0 && _hub.SourceRuntimeMats[0] != null)
                    ? _hub.SourceRuntimeMats[0].GetColor(BaseColorId).a
                    : -1f;
                GUI.Label(new Rect(10, y, 260, 20), $"Hub RT (a={hubAlpha:F2})");
                GUI.DrawTexture(new Rect(10, y + 20, previewSize, previewSize), _hub.ColorRT, ScaleMode.ScaleToFit, alphaBlend: true);
            }
        }

        private static readonly string[] BaseColorNames =
        {
            "baseColorFactor",
            "_BaseColor",
            "_Color"
        };

        private static readonly string[] EmissionColorNames =
        {
            "emissiveFactor",
            "_EmissionColor"
        };

        private static readonly string[] BaseTextureNames =
        {
            "baseColorTexture",
            "_BaseMap",
            "_MainTex"
        };

        private static readonly string[] MetallicRoughnessTextureNames =
        {
            "metallicRoughnessTexture",
            "_MetallicGlossMap"
        };

        private static readonly string[] NormalTextureNames =
        {
            "normalTexture",
            "_BumpMap"
        };

        private static readonly string[] OcclusionTextureNames =
        {
            "occlusionTexture",
            "_OcclusionMap"
        };

        private static readonly string[] EmissionTextureNames =
        {
            "emissiveTexture",
            "_EmissionMap"
        };

        private static void CopyPBRProperties(Material source, Material target)
        {
            if (source == null || target == null)
                return;

            CopyColorProperty(source, target, BaseColorNames);
            CopyColorProperty(source, target, EmissionColorNames);

            CopyFloatProperty(source, target, "metallicFactor");
            CopyFloatProperty(source, target, "roughnessFactor");
            CopyFloatProperty(source, target, "normalScale");
            CopyFloatProperty(source, target, "occlusionStrength");
            CopyFloatProperty(source, target, "alphaCutoff");

            // glTFast shows KTX2 textures (top row first) through a flipped texture transform; the dither graph applies the transforms
            // only with its keyword (UnityGLTF "Enable Texture Transforms")
            bool transformed = CopyTextureWithTransform(source, target, BaseTextureNames);
            transformed |= CopyTextureWithTransform(source, target, MetallicRoughnessTextureNames);
            transformed |= CopyTextureWithTransform(source, target, NormalTextureNames);
            transformed |= CopyTextureWithTransform(source, target, OcclusionTextureNames);
            transformed |= CopyTextureWithTransform(source, target, EmissionTextureNames);
            if (transformed)
            {
                target.EnableKeyword(TextureTransformKeyword);
                target.SetFloat(TextureTransformToggle, 1f); // the toggle property behind the keyword, so a validated copy keeps it
            }
        }

        private static void CopyColorProperty(Material source, Material target, string[] candidates)
        {
            if (!TryFindFirstProperty(source, candidates, out string srcProp))
                return;

            Color col = source.GetColor(srcProp);

            if (TryFindFirstProperty(target, candidates, out string dstProp))
            {
                target.SetColor(dstProp, col);
            }
        }

        private static void CopyFloatProperty(Material source, Material target, string propertyName)
        {
            if (source.HasProperty(propertyName) && target.HasProperty(propertyName))
            {
                target.SetFloat(propertyName, source.GetFloat(propertyName));
            }
        }

        /// <summary>Copies the first texture property found and its scale/offset; true if a texture with a transform other than identity was copied.</summary>
        private static bool CopyTextureWithTransform(Material source, Material target, string[] candidates)
        {
            if (!TryFindFirstProperty(source, candidates, out string srcProp))
                return false;

            Texture tex = source.GetTexture(srcProp);
            Vector2 scale = source.GetTextureScale(srcProp);
            Vector2 offset = source.GetTextureOffset(srcProp);

            if (TryFindFirstProperty(target, candidates, out string dstProp))
            {
                target.SetTexture(dstProp, tex);
                target.SetTextureScale(dstProp, scale);
                target.SetTextureOffset(dstProp, offset);
                return tex != null && (scale != Vector2.one || offset != Vector2.zero);
            }
            return false;
        }

        private static bool TryFindFirstProperty(Material mat, string[] candidates, out string foundName)
        {
            foreach (string candidate in candidates)
            {
                if (mat.HasProperty(candidate))
                {
                    foundName = candidate;
                    return true;
                }
            }

            foundName = null;
            return false;
        }

        private void InitializeLowRpmMaterials()
        {
            ReleaseLowRpmMaterials();

            foreach (GameObject obj in lowRpmObjects)
            {
                if (obj == null)
                    continue;

                Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);

                foreach (Renderer renderer in renderers)
                {
                    if (renderer == null)
                        continue;

                    Material[] originals = renderer.sharedMaterials;
                    Material[] runtime = new Material[originals.Length];

                    for (int i = 0; i < originals.Length; i++)
                    {
                        if (originals[i] == null)
                            continue;

                        if (lowRpmDitherMaterial == null)
                        {
                            Debug.LogError("Low RPM Dither Material is missing!", this);
                            continue;
                        }

                        runtime[i] = new Material(lowRpmDitherMaterial)
                        {
                            name = originals[i].name + "_LowRPM_Dither_Runtime"
                        };

                        CopyPBRProperties(originals[i], runtime[i]);
                        runtime[i].SetFloat("_AlphaClip", 1f);
                        runtime[i].SetFloat(DitherAlphaID, 1f);
                    }

                    _lowRpmRendererStates.Add(new LowRpmRendererState
                    {
                        Renderer = renderer,
                        OriginalMaterials = originals,
                        RuntimeMaterials = runtime
                    });

                    if (_lowRpmRendererStates[0].OriginalMaterials != null &&
                        _lowRpmRendererStates[0].OriginalMaterials.Length > 0)
                    {
                        LogPBRGraphProperties(_lowRpmRendererStates[0].OriginalMaterials[0]);
                    }
                }
            }
        }

        private void UpdateLowRpmMaterials(float transparency)
        {
            transparency = Mathf.Clamp01(transparency);

            foreach (LowRpmRendererState state in _lowRpmRendererStates)
            {
                if (state.Renderer == null)
                    continue;

                if (!state.UsingRuntimeMaterials)
                {
                    state.Renderer.sharedMaterials = state.RuntimeMaterials;
                    state.UsingRuntimeMaterials = true;
                }

                foreach (Material mat in state.RuntimeMaterials)
                {
                    if (mat == null)
                        continue;

                    if (mat.HasProperty(DitherAlphaID))
                    {
                        mat.SetFloat(DitherAlphaID, transparency);
                    }
                }
            }
        }

        private void ReleaseLowRpmMaterials()
        {
            foreach (LowRpmRendererState state in _lowRpmRendererStates)
            {
                if (state.Renderer != null)
                    state.Renderer.sharedMaterials = state.OriginalMaterials;

                if (state.RuntimeMaterials == null)
                    continue;

                foreach (Material mat in state.RuntimeMaterials)
                {
                    if (mat != null)
                        Destroy(mat);
                }
            }

            _lowRpmRendererStates.Clear();
        }

        /// <summary>
        /// Evaluates RPM-faded parameters from <paramref name="initialParams"/> (at/below <paramref name="rpmFadeStart"/>)
        /// to <paramref name="targetParams"/> (at/above <paramref name="rpmFadeEnd"/>) using <c>Step</c>
        /// and a fast-rising quarter-sine curve for transparencies ending at <c>rpmFadeEnd * transparencyEndFactor</c>.
        /// </summary>
        public static void EvaluateRpmFadedParameters(
            in RotorBlurFadeParameters targetParams,
            in RotorBlurFadeParameters initialParams,
            float currentRpm,
            float rpmFadeStart,
            float rpmFadeEnd,
            out RotorBlurFadeParameters output,
            float transparencyEndFactor = 1f)
        {
            float absRpm = Mathf.Abs(currentRpm);
            float blend;

            if (rpmFadeEnd <= rpmFadeStart)
            {
                blend = absRpm >= rpmFadeEnd ? 1f : 0f;
            }
            else
            {
                blend = Mathf.Clamp01(Step(absRpm, rpmFadeStart, 0f, rpmFadeEnd, 1f));
            }

            float transparencyTargetRpm = Mathf.Max(
                rpmFadeStart + 0.001f,
                rpmFadeEnd * Mathf.Clamp(transparencyEndFactor, 0.05f, 1f)
            );
            float u = Mathf.Clamp01(Mathf.InverseLerp(rpmFadeStart, transparencyTargetRpm, absRpm));
            float transparencyBlend = Mathf.Sin(u * Mathf.PI * 0.5f);

            output = new RotorBlurFadeParameters
            {
                BladeSpreadDeg = Mathf.Lerp(initialParams.BladeSpreadDeg, targetParams.BladeSpreadDeg, blend),
                BladeSpreading = Mathf.Lerp(initialParams.BladeSpreading, targetParams.BladeSpreading, blend),
                BladeSigma = Mathf.Lerp(initialParams.BladeSigma, targetParams.BladeSigma, blend),
                BladeTransparency = Mathf.Lerp(initialParams.BladeTransparency, targetParams.BladeTransparency, transparencyBlend),
                HubSpreadDeg = Mathf.Lerp(initialParams.HubSpreadDeg, targetParams.HubSpreadDeg, blend),
                HubSpreading = Mathf.Lerp(initialParams.HubSpreading, targetParams.HubSpreading, blend),
                HubSigma = Mathf.Lerp(initialParams.HubSigma, targetParams.HubSigma, blend),
                HubTransparency = Mathf.Lerp(initialParams.HubTransparency, targetParams.HubTransparency, transparencyBlend)
            };
        }

        private MaterialOverrideConfigBlade GetBladeMaterialConfig(float effectiveTransparency) => new MaterialOverrideConfigBlade
        {
            OverrideBaseColor = overrideBladeBaseColor,
            BaseColor = bladeBaseColorOverride,
            OverrideSpecColor = overrideBladeSpecColor,
            SpecColor = bladeSpecColorOverride,
            OverrideSpecIntensity = overrideBladeSpecIntensity,
            SpecIntensity = bladeSpecIntensityOverride,
            OverrideSpecSharpness = overrideBladeSpecSharpness,
            SpecSharpness = bladeSpecSharpnessOverride,
            OverrideSpecThreshold = overrideBladeSpecThreshold,
            SpecThreshold = bladeSpecThresholdOverride,    
            OverrideSmoothness = overrideBladeSmoothness,
            Smoothness = bladeSmoothnessOverride,
            OverrideDiffuseStrength = overrideBladeDiffuseStrength,
            DiffuseStrength = bladeDiffuseStrengthOverride,
            OverrideAmbientStrength = overrideBladeAmbientStrength,
            AmbientStrength = bladeAmbientStrengthOverride,
            OverrideEnvReflectionIntensity = overrideBladeEnvReflectionIntensity,
            EnvReflectionIntensity = bladeEnvReflectionIntensityOverride,
            Transparency = effectiveTransparency
        };

        private MaterialOverrideConfigHub GetHubMaterialConfig(float effectiveTransparency) => new MaterialOverrideConfigHub
        {
            OverrideBaseColor = overrideHubBaseColor,
            BaseColor = hubBaseColorOverride,
            OverrideMetallic = overrideHubMetallic,
            Metallic = hubMetallicOverride,
            OverrideSmoothness = overrideHubSmoothness,
            Smoothness = hubSmoothnessOverride,
            SpecularHighlights = hubSpecularHighlights,
            EnvironmentReflections = hubEnvironmentReflections,
            Transparency = effectiveTransparency
        };

#if UNITY_EDITOR
        private void OnValidate()
        {
            // automatically assign materials
            if (lowRpmDitherMaterial == null)
            {
                lowRpmDitherMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/RotorBlur/Mat_PBRGraphDither.mat");
            }
            if (boundRotorBladesBlurMaterial == null)
            {
                boundRotorBladesBlurMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/RotorBlur/Mat_Rotor_Blades_Blur_Bound.mat");
            }
            if (sourceRotorBladesBlurMaterial == null)
            {
                sourceRotorBladesBlurMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/RotorBlur/Mat_Rotor_Blades_Blur_Source.mat");
            }
            if (boundRotorHubBlurMaterial == null)
            {
                boundRotorHubBlurMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/RotorBlur/Mat_Rotor_Hub_Blur_Bound.mat");
            }
            if (sourceRotorHubBlurMaterial == null)
            {
                sourceRotorHubBlurMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/RotorBlur/Mat_Rotor_Hub_Blur_Source.mat");
            }
        }
#endif

        private void Awake()
        {
            Initialize();
        }

        private void OnEnable()
        {
            if (!_activeControllers.Contains(this))
            {
                _activeControllers.Add(this);
            }

            if (_initialized)
            {
                SetSourceRenderersVisible(_blade, false);
                SetSourceRenderersVisible(_hub, false);
            }
        }

        private void OnDisable()
        {
            _activeControllers.Remove(this);
            SetSourceRenderersVisible(_blade, true);
            SetSourceRenderersVisible(_hub, true);
            UpdateLowRpmMaterials(0f);

            foreach (GameObject obj in lowRpmObjects)
            {
                if (obj != null)
                    obj.SetActive(true);
            }

            if (_blade.BoundRenderer != null)
                _blade.BoundRenderer.enabled = false;

            if (_hub.BoundRenderer != null)
                _hub.BoundRenderer.enabled = false;

            if (_activeControllers.Count == 0 && _sharedCaptureCam != null)
            {
                Destroy(_sharedCaptureCam.gameObject);
                _sharedCaptureCam = null;
            }
        }

        public bool Initialize()
        {
            _initialized = false;

            if (_captureLayer == -1)
            {
                _captureLayer = LayerMask.NameToLayer(captureLayerName);
            }

            if (_captureLayer == -1)
            {
                Debug.LogError(
                    $"[{nameof(RotorBlurController)}] Layer '{captureLayerName}' is missing in Project Settings.",
                    this
                );
                return false;
            }

            // This component must be attached directly to Mainrotor_Blur.
            Transform blurRoot = transform;

            EnsureSharedCaptureCamera();
            _useCaptureRenderer = ResolveCaptureRenderer();

            RotorBlurFadeParameters targetParams = GetTargetFadeParameters();
            RotorBlurFadeParameters initialParams = GetInitialFadeParameters();
            EvaluateRpmFadedParameters(targetParams, initialParams, rpm, rpmFadeStart, rpmFadeEnd, out RotorBlurFadeParameters activeParams);

            int bladeCapacity = Mathf.Max(1, bladeCount * Mathf.Max(1, bladeSpreadSamples));
            int hubCapacity = Mathf.Max(1, hubCount * Mathf.Max(1, hubSpreadSamples));

            bool bladeOk = SetupSubSystem(
                _blade,
                blurRoot,
                bladeName,
                bladeBoundName,
                bladeTextureSize,
                bladeBoundSortingOrder,
                bladeCapacity,
                boundRotorBladesBlurMaterial,
                isBlade: true,
                activeParams.BladeTransparency
            );

            bool hubOk = SetupSubSystem(
                _hub,
                blurRoot,
                hubName,
                hubBoundName,
                hubTextureSize,
                hubBoundSortingOrder,
                hubCapacity,
                boundRotorHubBlurMaterial,
                isBlade: false,
                activeParams.HubTransparency
            );

            if (!bladeOk || !hubOk)
            {
                return false;
            }

            InitializeLowRpmMaterials();
            CacheBladeBoundDeformationData();
            DeformBladeBound(cone_angle_deg, blade_angle_deg, flap_A_deg, flap_B_deg, force: true);
            ApplyMaterialSettings(activeParams.BladeTransparency, activeParams.HubTransparency);
            UpdateLowRpmVisibility(activeParams);

            SetSourceRenderersVisible(_blade, false);
            SetSourceRenderersVisible(_hub, false);

            _initialized = true;
            return true;
        }

        private bool SetupSubSystem(
            SubSystemState state,
            Transform blurRoot,
            string srcName,
            string bndName,
            int texSize,
            int sortingOrder,
            int matrixCapacity,
            Material boundBlurTemplate,
            bool isBlade,
            float effectiveTransparency)
        {
            state.SourceTransform = blurRoot.Find(srcName);
            state.BoundTransform = blurRoot.Find(bndName);

            if (state.SourceTransform == null || state.BoundTransform == null)
            {
                Debug.LogError($"[{nameof(RotorBlurController)}] Missing '{srcName}' or '{bndName}' under '{blurRoot.name}'.", this);
                return false;
            }

            state.SourceMesh = GetMesh(state.SourceTransform);
            state.BoundMesh = GetMesh(state.BoundTransform);
            state.SourceRenderer = state.SourceTransform.GetComponent<Renderer>();
            state.BoundRenderer = state.BoundTransform.GetComponent<Renderer>();

            if (state.SourceMesh == null || state.BoundMesh == null || state.SourceRenderer == null || state.BoundRenderer == null)
            {
                Debug.LogError($"[{nameof(RotorBlurController)}] Missing Mesh or Renderer on '{srcName}' or '{bndName}'.", this);
                return false;
            }

            SetLayerRecursive(state.SourceTransform, _captureLayer);

            state.BoundRenderer.sortingOrder = sortingOrder;
            Material boundTemplate = boundBlurTemplate != null ? boundBlurTemplate : state.BoundRenderer.sharedMaterial;
            state.BoundRuntimeMat = boundTemplate != null ? new Material(boundTemplate) { name = $"{boundTemplate.name}_{bndName}" } : null;
            if (state.BoundRuntimeMat != null)
            {
                state.BoundRenderer.sharedMaterial = state.BoundRuntimeMat;
            }

            Material[] origMats = state.SourceRenderer.sharedMaterials;
            int matCount = Mathf.Max(1, origMats != null ? origMats.Length : 1);
            state.SourceRuntimeMats = new Material[matCount];

            if (isBlade)
            {
                MaterialOverrideConfigBlade bladeConfig = GetBladeMaterialConfig(effectiveTransparency);
                for (int i = 0; i < matCount; i++)
                {
                    Material orig = (origMats != null && i < origMats.Length) ? origMats[i] : null;
                    state.SourceRuntimeMats[i] = CreateBladeSourceMaterial(
                        orig,
                        $"{srcName}_RuntimeMat_{i}",
                        enableInstancing: true,
                        bladeConfig
                    );
                }
            }
            else
            {
                MaterialOverrideConfigHub hubConfig = GetHubMaterialConfig(effectiveTransparency);
                for (int i = 0; i < matCount; i++)
                {
                    Material orig = (origMats != null && i < origMats.Length) ? origMats[i] : null;
                    state.SourceRuntimeMats[i] = CreateHubSourceMaterial(
                        orig,
                        $"{srcName}_RuntimeMat_{i}",
                        enableInstancing: true,
                        hubConfig
                    );
                }
            }

            state.SourceRenderer.sharedMaterials = state.SourceRuntimeMats;

            state.Matrices = new Matrix4x4[Mathf.Max(1, matrixCapacity)];
            RebuildRenderTextures(state, texSize);
            BindTexturesToBoundMaterial(state);

            return true;
        }

        private void RebuildRenderTextures(SubSystemState state, int size)
        {
            int clamped = Mathf.Max(16, size);
            if (state.ColorRT != null && state.AllocatedSize == clamped)
            {
                return;
            }

            ReleaseSubSystemRenderTextures(state);

            state.ColorRT = new RenderTexture(clamped, clamped, 24, colorRTFormat)
            {
                name = $"{state.SourceTransform.name}_ColorRT_{clamped}",
                filterMode = FilterMode.Bilinear,
                antiAliasing = 1
            };
            state.ColorRT.Create();

            state.DepthRT = new RenderTexture(clamped, clamped, 24, RenderTextureFormat.Depth)
            {
                name = $"{state.SourceTransform.name}_DepthRT_{clamped}",
                filterMode = FilterMode.Point,
                antiAliasing = 1
            };
            state.DepthRT.Create();

            state.AllocatedSize = clamped;
            BindTexturesToBoundMaterial(state);
        }

        private void BindTexturesToBoundMaterial(SubSystemState state)
        {
            if (state.BoundRuntimeMat == null)
            {
                return;
            }

            if (state.ColorRT != null && state.BoundRuntimeMat.HasProperty(MainTexId))
            {
                state.BoundRuntimeMat.SetTexture(MainTexId, state.ColorRT);
            }

            if (state.BoundRuntimeMat.HasProperty(DepthTexId))
            {
                bool useRealDepth = renderDepth && !bypassDepthTexture && state.DepthRT != null;
                Texture depthTex = useRealDepth ? (Texture)state.DepthRT : Texture2D.whiteTexture;
                state.BoundRuntimeMat.SetTexture(DepthTexId, depthTex);
            }
        }

        private bool ResolveCaptureRenderer()
        {
            if (!receiveSceneShadows)
            {
                return false;
            }

            UniversalRenderPipelineAsset asset = UniversalRenderPipeline.asset;

            // GetRenderer() falls back to the default renderer for an invalid index.
            if (asset != null && asset.GetRenderer(captureRendererIndex) != asset.GetRenderer(-1))
            {
                return true;
            }

            Debug.LogWarning(
                $"[{nameof(RotorBlurController)}] Capture Renderer Index {captureRendererIndex} is missing or equals the default renderer in the URP asset. " +
                "Scene shadows on the rotor are disabled; see README 'Capture renderer (rotor shadows)'.",
                this
            );
            return false;
        }

        private static void EnsureSharedCaptureCamera()
        {
            if (_sharedCaptureCam != null)
            {
                return;
            }

            var camGO = new GameObject("Shared_RotorCaptureCamera");
            camGO.hideFlags = HideFlags.HideAndDontSave;

            _sharedCaptureCam = camGO.AddComponent<Camera>();
            _sharedCaptureCam.enabled = false;
            _sharedCaptureCam.clearFlags = CameraClearFlags.SolidColor;
            _sharedCaptureCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _sharedCaptureCam.useOcclusionCulling = false;
            _sharedCaptureCam.cullingMask = _captureLayer >= 0 ? (1 << _captureLayer) : 0;

            var urpData = camGO.GetComponent<UniversalAdditionalCameraData>() ?? camGO.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderType = CameraRenderType.Base;
            urpData.renderPostProcessing = false;
            urpData.renderShadows = true;
            urpData.antialiasing = AntialiasingMode.None;
        }

        private void LateUpdate()
        {
            if (!_initialized)
            {
                return;
            }

            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                return;
            }

            EnsureSharedCaptureCamera();
            RebuildRenderTextures(_blade, bladeTextureSize);
            RebuildRenderTextures(_hub, hubTextureSize);

            float dt = Time.deltaTime;

            RotorBlurFadeParameters targetParams = GetTargetFadeParameters();
            RotorBlurFadeParameters initialParams = GetInitialFadeParameters();
            EvaluateRpmFadedParameters(targetParams, initialParams, rpm, rpmFadeStart, rpmFadeEnd, out RotorBlurFadeParameters activeParams);

            float activeBladeSpreading = automaticSpreading ? CalculateSpreading(rpm, bladeCount, dt) : activeParams.BladeSpreading;
            float activeHubSpreading = automaticSpreading ? CalculateSpreading(rpm, hubCount, dt): activeParams.HubSpreading;

            DeformBladeBound(cone_angle_deg, blade_angle_deg, flap_A_deg, flap_B_deg, force: false);
            UpdateLowRpmVisibility(activeParams);

            RenderSubSystem(
                _hub,
                mainCam,
                activeHubSpreading,
                activeParams.HubSigma,
                hubCount,
                hubSpreadSamples,
                activeParams.HubSpreadDeg,
                applyBladePitchAndCone: false
            );

            RenderSubSystem(
                _blade,
                mainCam,
                activeBladeSpreading,
                activeParams.BladeSigma,
                bladeCount,
                bladeSpreadSamples,
                activeParams.BladeSpreadDeg,
                applyBladePitchAndCone: true
            );

#if UNITY_EDITOR
            RenderInstancesToSceneView(_blade);
            RenderInstancesToSceneView(_hub);
#endif

            if (logProjectionDebug && Time.unscaledTime >= _nextDiagLogTime)
            {
                _nextDiagLogTime = Time.unscaledTime + diagnosticLogIntervalSec;
                LogProjectionDebug(activeBladeSpreading, activeHubSpreading, activeParams);
            }
        }

        private void UpdateLowRpmVisibility(in RotorBlurFadeParameters activeParams)
        {
            float absRpm = Mathf.Abs(rpm);

            float lowThreshold = lowRpmGeometryThreshold; // e.g. 50 RPM
            float blurThreshold = Mathf.Max(rpmFadeStart, lowThreshold + 0.001f); // e.g. 150 RPM

            // --------------------------------------------------
            // LOW RPM GEOMETRY
            // --------------------------------------------------

            bool lowGeometryActive = absRpm < blurThreshold;

            foreach (GameObject obj in lowRpmObjects)
            {
                if (obj != null && obj.activeSelf != lowGeometryActive)
                    obj.SetActive(lowGeometryActive);
            }

            float lowGeometryTransparency = 1f - Mathf.InverseLerp(lowThreshold, blurThreshold, absRpm); // Dither
            UpdateLowRpmMaterials(lowGeometryTransparency);

            // --------------------------------------------------
            // BLUR GEOMETRY
            // --------------------------------------------------

            float blurTransition = Mathf.Clamp01(
                Mathf.InverseLerp(lowThreshold, blurThreshold, absRpm)
            );

            bool blurActive = absRpm > lowThreshold;

            float bladeTransparency;
            float hubTransparency;

            if (absRpm < blurThreshold)
            {
                // Crossfade from invisible to initial transparency.
                bladeTransparency = Mathf.Lerp(
                    1f,
                    initialBladeTransparency,
                    blurTransition
                );

                hubTransparency = Mathf.Lerp(
                    1f,
                    initialHubTransparency,
                    blurTransition
                );
            }
            else
            {
                // Existing RPM fade implementation.
                bladeTransparency = activeParams.BladeTransparency;
                hubTransparency = activeParams.HubTransparency;
            }

            ApplyMaterialSettings(
                bladeTransparency,
                hubTransparency
            );

            // --------------------------------------------------
            // BLUR BOUND VISIBILITY
            // --------------------------------------------------

            if (_blade.BoundRenderer != null)
            {
                _blade.BoundRenderer.enabled =
                    blurActive && bladeTransparency < 0.999f;
            }

            if (_hub.BoundRenderer != null)
            {
                _hub.BoundRenderer.enabled =
                    blurActive && hubTransparency < 0.999f;
            }
        }

        private void ConfigureCaptureCamera(Camera mainCam, SubSystemState state)
        {
            _sharedCaptureCam.CopyFrom(mainCam);
            _sharedCaptureCam.enabled = false;
            var additionalData = _sharedCaptureCam.GetUniversalAdditionalCameraData();

            additionalData.renderShadows = _useCaptureRenderer;
            additionalData.SetRenderer(_useCaptureRenderer ? captureRendererIndex : -1);
            _sharedCaptureCam.targetTexture = null;
            int captureMask = 1 << _captureLayer;
            _sharedCaptureCam.cullingMask = _useCaptureRenderer ? shadowCasterLayers.value | captureMask : captureMask;
            _sharedCaptureCam.clearFlags = CameraClearFlags.SolidColor;
            _sharedCaptureCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _sharedCaptureCam.useOcclusionCulling = false;
            _sharedCaptureCam.rect = new Rect(0f, 0f, 1f, 1f);
            _sharedCaptureCam.aspect = mainCam.aspect;
            _sharedCaptureCam.transform.SetPositionAndRotation(mainCam.transform.position, mainCam.transform.rotation);

            Bounds captureBounds = state.BoundRenderer.bounds;
            if (state.SourceRenderer != null)
            {
                captureBounds.Encapsulate(state.SourceRenderer.bounds);
            }

            Vector3 extents = captureBounds.extents;
            Transform captureTransform = _sharedCaptureCam.transform;
            float halfDepth =
                Mathf.Abs(captureTransform.forward.x) * extents.x +
                Mathf.Abs(captureTransform.forward.y) * extents.y +
                Mathf.Abs(captureTransform.forward.z) * extents.z;

            float radius = Mathf.Max(extents.magnitude, 0.01f);
            float distance = captureTransform.InverseTransformPoint(captureBounds.center).z;

            if (controlClipping)
            {
                float clipRadius = Mathf.Max(
                    halfDepth * 1.05f,
                    radius / Mathf.Max(clippingDivisor, 0.01f)
                );
                _sharedCaptureCam.nearClipPlane = Mathf.Max(0.01f, distance - clipRadius);
                _sharedCaptureCam.farClipPlane = Mathf.Max(
                    _sharedCaptureCam.nearClipPlane + 0.01f,
                    distance + clipRadius
                );
            }
            else
            {
                _sharedCaptureCam.nearClipPlane = 0.01f;
                _sharedCaptureCam.farClipPlane = 1000f;
            }
        }

        private void RenderSubSystem(
            SubSystemState state,
            Camera mainCam,
            float activeSpreading,
            float activeSigma,
            int count,
            int spreadSamples,
            float spreadDeg,
            bool applyBladePitchAndCone)
        {
            if (_sharedCaptureCam == null || state.ColorRT == null || state.SourceMesh == null ||
                state.SourceRuntimeMats == null || state.SourceRuntimeMats.Length == 0 ||
                (state.BoundRenderer != null && !state.BoundRenderer.enabled))
            {
                return;
            }

            int instanceCount = BuildInstanceMatrices(state, count, spreadSamples, spreadDeg, applyBladePitchAndCone);
            state.PreviewInstanceCount = instanceCount;
            if (instanceCount <= 0)
            {
                return;
            }

            ConfigureCaptureCamera(mainCam, state);
            SetSourceRenderersVisible(state, true);

            int subMeshCount = Mathf.Max(1, state.SourceMesh.subMeshCount);
            for (int subMesh = 0; subMesh < subMeshCount; subMesh++)
            {
                Material matToUse = state.SourceRuntimeMats[Mathf.Min(subMesh, state.SourceRuntimeMats.Length - 1)];
                if (matToUse == null)
                {
                    continue;
                }

                if (!matToUse.enableInstancing)
                {
                    matToUse.enableInstancing = true;
                }

                var rp = new RenderParams(matToUse)
                {
                    camera = _sharedCaptureCam,
                    layer = _captureLayer >= 0 ? _captureLayer : 0,
                    worldBounds = new Bounds(state.SourceTransform.position, Vector3.one * 10f),
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true
                };

                Graphics.RenderMeshInstanced(rp, state.SourceMesh, subMesh, state.Matrices, instanceCount);
            }

            _sharedCaptureCam.targetTexture = state.ColorRT;
            _sharedCaptureCam.Render();

            if (renderDepth && !bypassDepthTexture && state.DepthRT != null)
            {
                // Depth needs no shadow casters.
                _sharedCaptureCam.cullingMask = 1 << _captureLayer;
                _sharedCaptureCam.targetTexture = state.DepthRT;
                _sharedCaptureCam.Render();
            }

            Matrix4x4 captureProj = _sharedCaptureCam.projectionMatrix;
            Matrix4x4 worldToCam = _sharedCaptureCam.worldToCameraMatrix;
            _sharedCaptureCam.targetTexture = null;

            SetSourceRenderersVisible(state, false);

            UpdateBoundBlurShaderUniforms(state, captureProj, worldToCam, activeSpreading, activeSigma);
        }

        private void UpdateBoundBlurShaderUniforms(
            SubSystemState state,
            Matrix4x4 captureProj,
            Matrix4x4 worldToCam,
            float activeSpreading,
            float activeSigma)
        {
            Material mat = state.BoundRuntimeMat;

            if (mat == null || state.BoundRenderer == null)
                return;

            BindTexturesToBoundMaterial(state);

            Matrix4x4 sampleMatrix = (
                GL.GetGPUProjectionMatrix(captureProj, false) *
                worldToCam *
                state.BoundRenderer.transform.localToWorldMatrix
            ).transpose;

            for (int row = 0; row < 4; row++)
            {
                sampleMatrix[row, 0] =
                    0.5f * (sampleMatrix[row, 0] + sampleMatrix[row, 3]);

                sampleMatrix[row, 1] =
                    0.5f * (sampleMatrix[row, 1] + sampleMatrix[row, 3]);
            }

            float determinant = sampleMatrix.determinant;

            if (Mathf.Abs(determinant) < 1e-8f)
            {
                Debug.LogError(
                    $"[{state.Label}] Singular sampling matrix. det={determinant:E5}",
                    this
                );
                return;
            }

            mat.SetMatrix(SampleMatrixId, sampleMatrix);
            mat.SetMatrix(SampleMatrixInvId, sampleMatrix.inverse);

            mat.SetFloat(SpreadingId, activeSpreading);
            mat.SetFloat(SigmaId, activeSigma);
        }

        private void LogProjectionDebug(
            float activeBladeSpreading,
            float activeHubSpreading,
            in RotorBlurFadeParameters activeParams)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[{nameof(RotorBlurController)}] ProjDebug (rpm={rpm:F1}, bladeSpread={activeBladeSpreading:F2}, hubSpread={activeHubSpreading:F2}, bladeSigma={activeParams.BladeSigma:F2}, hubSigma={activeParams.HubSigma:F2}, bladeTransp={activeParams.BladeTransparency:F2}, hubTransp={activeParams.HubTransparency:F2}, bypassDepth={bypassDepthTexture}):");
            AppendSubSystemProjDebug(sb, _blade, bladeCount, bladeSpreadSamples, activeParams.BladeSpreadDeg);
            AppendSubSystemProjDebug(sb, _hub, hubCount, hubSpreadSamples, activeParams.HubSpreadDeg);
            Debug.Log(sb.ToString().TrimEnd(), this);
        }

        private static void AppendSubSystemProjDebug(
            StringBuilder sb,
            SubSystemState state,
            int count,
            int samples,
            float spreadDeg)
        {
            if (state.BoundRuntimeMat == null || state.BoundRenderer == null)
            {
                sb.AppendLine($"  - {state.Label}: missing BoundRuntimeMat or BoundRenderer");
                return;
            }

            Matrix4x4 m = state.BoundRuntimeMat.HasProperty(SampleMatrixId)
                ? state.BoundRuntimeMat.GetMatrix(SampleMatrixId)
                : Matrix4x4.zero;

            int subMeshes = state.SourceMesh != null ? state.SourceMesh.subMeshCount : 0;
            int matSlots = state.SourceRuntimeMats != null ? state.SourceRuntimeMats.Length : 0;

            sb.AppendLine(
                $"  - {state.Label}: count={count}, samples={samples}, spreadDeg={spreadDeg:F1}, " +
                $"subMeshes={subMeshes}, mats={matSlots}, det={m.determinant:E2}"
            );
        }

        private int BuildInstanceMatrices(
            SubSystemState state,
            int count,
            int samples,
            float spreadDeg,
            bool applyBladePitchAndCone)
        {
            Transform origin = state.SourceTransform;
            Quaternion diskTilt = Quaternion.Euler(-flap_B_deg, 0f, flap_A_deg);

            int elements = Mathf.Max(1, count);
            int sampleCount = Mathf.Max(1, samples);
            int total = Mathf.Min(elements * sampleCount, 1023);

            if (state.Matrices.Length < total)
            {
                state.Matrices = new Matrix4x4[total];
            }

            float stepPerElement = 360f / elements;
            int idx = 0;

            for (int b = 0; b < elements && idx < total; b++)
            {
                //float baseAzimuth = _rotorPhaseDeg + b * stepPerElement;
                float baseAzimuth = rotor_rotation_angle_phi + b * stepPerElement;
                for (int s = 0; s < sampleCount && idx < total; s++)
                {
                    float frac = sampleCount == 1 ? 0f : (s / (float)(sampleCount - 1)) - 0.5f;
                    float azimuth = baseAzimuth + frac * spreadDeg;

                    Quaternion azRot = Quaternion.Euler(0f, azimuth, 0f);
                    Quaternion rot;

                    if (applyBladePitchAndCone)
                    {
                        Quaternion coneRot = Quaternion.Euler(0f, 0f, -cone_angle_deg);
                        Quaternion pitchRot = Quaternion.Euler(-blade_angle_deg, 0f, 0f);
                        rot = origin.rotation * diskTilt * azRot * coneRot * pitchRot;
                    }
                    else
                    {
                        rot = origin.rotation * diskTilt * azRot;
                    }

                    state.Matrices[idx++] = Matrix4x4.TRS(origin.position, rot, origin.lossyScale);
                }
            }

            return idx;
        }

        private void CacheBladeBoundDeformationData()
        {
            if (_blade.BoundMesh == null)
            {
                return;
            }

            if (!_blade.BoundMesh.isReadable)
            {
                Debug.LogWarning($"[{nameof(RotorBlurController)}] '{_blade.BoundMesh.name}' is not Read/Write enabled; bound deformation skipped.", this);
                return;
            }

            _runtimeBladeBoundMesh = Instantiate(_blade.BoundMesh);
            _runtimeBladeBoundMesh.name = $"{_blade.BoundMesh.name}_Runtime";
            _runtimeBladeBoundMesh.MarkDynamic();

            if (_blade.BoundTransform.TryGetComponent<MeshFilter>(out var mf))
            {
                mf.sharedMesh = _runtimeBladeBoundMesh;
            }

            _baseBladeBoundVerts = _runtimeBladeBoundMesh.vertices;
            int count = _baseBladeBoundVerts.Length;
            _deformedBladeBoundVerts = new Vector3[count];
            _bladeEdgeWeights = new float[count];
            _maxBladeRadialDist = 0f;

            for (int i = 0; i < count; i++)
            {
                Vector3 v = _baseBladeBoundVerts[i];
                float r = new Vector2(v.x, v.z).magnitude;
                if (r > _maxBladeRadialDist)
                {
                    _maxBladeRadialDist = r;
                }
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 v = _baseBladeBoundVerts[i];
                float r = new Vector2(v.x, v.z).magnitude;
                _bladeEdgeWeights[i] = Mathf.InverseLerp(innerBoreRadius, _maxBladeRadialDist, r);
            }
        }

        private void DeformBladeBound(float coneDeg, float bladeDeg, float flapADeg, float flapBDeg, bool force)
        {
            if (_runtimeBladeBoundMesh == null || _baseBladeBoundVerts == null)
            {
                return;
            }

            if (!force &&
                !float.IsNaN(_lastCone) &&
                Mathf.Abs(coneDeg - _lastCone) <= deformationChangeThreshold &&
                Mathf.Abs(bladeDeg - _lastBladeAngle) <= deformationChangeThreshold &&
                Mathf.Abs(flapADeg - _lastFlapA) <= deformationChangeThreshold &&
                Mathf.Abs(flapBDeg - _lastFlapB) <= deformationChangeThreshold)
            {
                return;
            }

            _lastCone = coneDeg;
            _lastBladeAngle = bladeDeg;
            _lastFlapA = flapADeg;
            _lastFlapB = flapBDeg;

            float conicalDeformation = Mathf.Tan(coneDeg * Mathf.Deg2Rad) * _maxBladeRadialDist;
            float estimatedBladeChord = _maxBladeRadialDist * 0.1f;
            float stretchingDeformation = Mathf.Abs(Mathf.Tan(bladeDeg * Mathf.Deg2Rad) * estimatedBladeChord) * 0.5f;
            Quaternion diskTilt = Quaternion.Euler(-flapBDeg, 0f, flapADeg);

            for (int i = 0; i < _baseBladeBoundVerts.Length; i++)
            {
                Vector3 vertex = _baseBladeBoundVerts[i];
                vertex.y += Mathf.Sign(vertex.y) * stretchingDeformation;
                vertex.y += _bladeEdgeWeights[i] * conicalDeformation;
                _deformedBladeBoundVerts[i] = diskTilt * vertex;
            }

            _runtimeBladeBoundMesh.vertices = _deformedBladeBoundVerts;
            _runtimeBladeBoundMesh.RecalculateNormals();
            _runtimeBladeBoundMesh.RecalculateBounds();
        }

        private Material CreateBladeSourceMaterial(
            Material original,
            string runtimeName,
            bool enableInstancing,
            MaterialOverrideConfigBlade config)
        {
            if (sourceRotorBladesBlurMaterial == null)
            {
                Debug.LogError("Rotor blade blur source material is missing!", this);
                return null;
            }

            Material mat = new Material(sourceRotorBladesBlurMaterial)
            {
                name = runtimeName,
                enableInstancing = enableInstancing
            };

            CopyBaseMapIfPresent(original, mat);
            ApplyBladeMaterialOverrideConfig(mat, original, config);

            Debug.Log(
                $"ROTOR BLADE MATERIAL DEBUG: {mat.name}\n" +
                $"Shader: {(mat.shader != null ? mat.shader.name : "NULL")}\n" +
                $"RenderQueue: {mat.renderQueue}\n" +
                $"BaseColor: {(mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId).ToString() : "MISSING")}"
            );

            return mat;
        }

        private Material CreateHubSourceMaterial(
            Material original,
            string runtimeName,
            bool enableInstancing,
            MaterialOverrideConfigHub config)
        {
            Material template = sourceRotorHubBlurMaterial != null ? sourceRotorHubBlurMaterial : sourceRotorBladesBlurMaterial;
            if (template == null)
            {
                Debug.LogError("Rotor hub blur source material is missing!", this);
                return null;
            }

            Material mat = new Material(template)
            {
                name = runtimeName,
                enableInstancing = enableInstancing
            };

            CopyBaseMapIfPresent(original, mat);

            if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f);
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 0f);
            if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, 0f);
            mat.SetOverrideTag("RenderType", "Transparent");

            mat.renderQueue = (int)RenderQueue.Transparent;

            // Explicit shader keyword configuration for URP/Lit
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");

            // Explicitly allow shadow reception
            mat.DisableKeyword("_RECEIVE_SHADOWS_OFF");

            // Ensure the material is transparent
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("ShadowCaster", true);

            ApplyHubMaterialOverrideConfig(mat, original, config);

            Debug.Log(
                $"ROTOR HUB MATERIAL DEBUG: {mat.name}\n" +
                $"Shader: {(mat.shader != null ? mat.shader.name : "NULL")}\n" +
                $"Surface: {(mat.HasProperty(SurfaceId) ? mat.GetFloat(SurfaceId).ToString() : "MISSING")}\n" +
                $"Blend: {(mat.HasProperty(BlendId) ? mat.GetFloat(BlendId).ToString() : "MISSING")}\n" +
                $"ZWrite: {(mat.HasProperty(ZWriteId) ? mat.GetFloat(ZWriteId).ToString() : "MISSING")}\n" +
                $"RenderQueue: {mat.renderQueue}\n" +
                $"Transparent Keyword: {mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")}\n" +
                $"BaseColor: {(mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId).ToString() : "MISSING")}"
            );

            return mat;
        }

        private static void CopyBaseMapIfPresent(Material original, Material target)
        {
            if (original == null || target == null || !target.HasProperty(BaseMapId))
                return;

            string property = null;
            if (original.HasProperty("_BaseMap") && original.GetTexture("_BaseMap") != null)
                property = "_BaseMap";
            else if (original.HasProperty("_MainTex") && original.GetTexture("_MainTex") != null)
                property = "_MainTex";
            else if (original.HasProperty("baseColorTexture") && original.GetTexture("baseColorTexture") != null)
                property = "baseColorTexture";

            if (property != null)
            {
                // with its transform: glTFast shows KTX2 textures (top row first) through a flipped one; both blur shaders apply _BaseMap_ST
                target.SetTexture(BaseMapId, original.GetTexture(property));
                target.SetTextureScale(BaseMapId, original.GetTextureScale(property));
                target.SetTextureOffset(BaseMapId, original.GetTextureOffset(property));
            }
        }

        private static void ApplyBladeMaterialOverrideConfig(Material mat, Material original, MaterialOverrideConfigBlade config)
        {
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty(BaseColorId))
            {
                Color col = config.OverrideBaseColor
                    ? config.BaseColor
                    : ResolveOriginalColor(original, Color.white);
                col.a = Mathf.Clamp01(1f - config.Transparency);
                mat.SetColor(BaseColorId, col);
            }

            if (mat.HasProperty(SpecColorId))
            {
                Color specCol = config.OverrideSpecColor
                    ? config.SpecColor
                    : (original != null && original.HasProperty(SpecColorId) ? original.GetColor(SpecColorId) : Color.white);
                mat.SetColor(SpecColorId, specCol);
            }

            ApplyOptionalFloatOverride(mat, original, SpecIntensityId, config.OverrideSpecIntensity, config.SpecIntensity, 2500f, 0f, 5000f);
            ApplyOptionalFloatOverride(mat, original, SpecSharpnessId, config.OverrideSpecSharpness, config.SpecSharpness, 50000f, 1f, 100000f);
            ApplyOptionalFloatOverride(mat, original, SpecThresholdId, config.OverrideSpecThreshold, config.SpecThreshold, 0f, 50f, 100f);
            ApplyOptionalFloatOverride(mat, original, SmoothnessId, config.OverrideSmoothness, config.Smoothness, 1.0f, 0.05f, 2.0f);
            ApplyOptionalFloatOverride(mat, original, DiffuseStrengthId, config.OverrideDiffuseStrength, config.DiffuseStrength, 5f, 0f, 10f);
            ApplyOptionalFloatOverride(mat, original, AmbientStrengthId, config.OverrideAmbientStrength, config.AmbientStrength, 0.4f, 0f, 1f);
            ApplyOptionalFloatOverride(mat, original, EnvReflectionIntensityId, config.OverrideEnvReflectionIntensity, config.EnvReflectionIntensity, 0f, 0f, 0.1f);
        }

        private static void ApplyHubMaterialOverrideConfig(Material mat, Material original, MaterialOverrideConfigHub config)
        {
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty(BaseColorId))
            {
                Color col = config.OverrideBaseColor
                    ? config.BaseColor
                    : ResolveOriginalColor(original, Color.white);
                col.a = Mathf.Clamp01(1f - config.Transparency);
                mat.SetColor(BaseColorId, col);
            }

            if (mat.HasProperty(MetallicId))
            {
                float metallic = config.OverrideMetallic
                    ? config.Metallic
                    : (original != null && original.HasProperty(MetallicId) ? original.GetFloat(MetallicId) : 0f);
                mat.SetFloat(MetallicId, Mathf.Clamp01(metallic));
            }

            if (mat.HasProperty(SmoothnessId))
            {
                float smoothness = config.OverrideSmoothness
                    ? config.Smoothness
                    : ResolveOriginalSmoothness(original, 0.5f);
                mat.SetFloat(SmoothnessId, Mathf.Clamp01(smoothness));
            }

            if (mat.HasProperty(SpecularHighlightsId))
            {
                mat.SetFloat(SpecularHighlightsId, config.SpecularHighlights ? 1f : 0f);
            }
            if (config.SpecularHighlights)
            {
                mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            else
            {
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }

            if (mat.HasProperty(EnvironmentReflectionsId))
            {
                mat.SetFloat(EnvironmentReflectionsId, config.EnvironmentReflections ? 1f : 0f);
            }
            if (config.EnvironmentReflections)
            {
                mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            else
            {
                mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
        }

        private static void ApplyOptionalFloatOverride(
            Material mat,
            Material original,
            int propertyId,
            bool overrideEnabled,
            float overrideValue,
            float defaultValue,
            float minVal,
            float maxVal)
        {
            if (!mat.HasProperty(propertyId))
                return;

            float value = overrideEnabled
                ? overrideValue
                : (original != null && original.HasProperty(propertyId) ? original.GetFloat(propertyId) : defaultValue);

            mat.SetFloat(propertyId, Mathf.Clamp(value, minVal, maxVal));
        }

        private static Color ResolveOriginalColor(Material original, Color fallback)
        {
            if (original == null)
                return fallback;
            if (original.HasProperty("_BaseColor"))
                return original.GetColor("_BaseColor");
            if (original.HasProperty("_Color"))
                return original.GetColor("_Color");
            if (original.HasProperty("baseColorFactor"))
                return original.GetColor("baseColorFactor");
            return fallback;
        }

        private static float ResolveOriginalSmoothness(Material original, float fallback)
        {
            if (original == null)
                return fallback;
            if (original.HasProperty("_Smoothness"))
                return original.GetFloat("_Smoothness");
            if (original.HasProperty("_Glossiness"))
                return original.GetFloat("_Glossiness");
            return fallback;
        }

        private void ApplyMaterialSettings(float effectiveBladeTransparency, float effectiveHubTransparency)
        {
            MaterialOverrideConfigBlade bladeConfig = GetBladeMaterialConfig(effectiveBladeTransparency);
            if (_blade.SourceRuntimeMats != null)
            {
                Material[] origBladeMats = _blade.SourceRenderer != null ? _blade.SourceRenderer.sharedMaterials : null;
                for (int i = 0; i < _blade.SourceRuntimeMats.Length; i++)
                {
                    Material orig = (origBladeMats != null && i < origBladeMats.Length) ? origBladeMats[i] : null;
                    ApplyBladeMaterialOverrideConfig(_blade.SourceRuntimeMats[i], orig, bladeConfig);
                }
            }

            MaterialOverrideConfigHub hubConfig = GetHubMaterialConfig(effectiveHubTransparency);
            if (_hub.SourceRuntimeMats != null)
            {
                Material[] origHubMats = _hub.SourceRenderer != null ? _hub.SourceRenderer.sharedMaterials : null;
                for (int i = 0; i < _hub.SourceRuntimeMats.Length; i++)
                {
                    Material orig = (origHubMats != null && i < origHubMats.Length) ? origHubMats[i] : null;
                    ApplyHubMaterialOverrideConfig(_hub.SourceRuntimeMats[i], orig, hubConfig);
                }
            }
        }

        private static float CalculateSpreading(float currentRpm, int bladesCount, float dt)
        {
            if (dt <= 0f)
            {
                return 0f;
            }

            int blades = Mathf.Max(1, bladesCount);
            float bladeSpacing = (360f / blades) * 0.25f;
            float frameSweep = Mathf.Abs(currentRpm) * 6f * dt;
            float bladePassesPerFrame = frameSweep / bladeSpacing;
            float fullDiscBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.55f, bladePassesPerFrame));
            return Mathf.Min(bladeSpacing, Mathf.Lerp(frameSweep, bladeSpacing, fullDiscBlend));
        }

        private static void SetSourceRenderersVisible(SubSystemState state, bool visible)
        {
            if (state.SourceRenderer != null)
            {
                state.SourceRenderer.forceRenderingOff = !visible;
            }
        }

        private static void SetLayerRecursive(Transform root, int layer)
        {
            if (root == null || layer < 0)
            {
                return;
            }

            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
            {
                SetLayerRecursive(root.GetChild(i), layer);
            }
        }

        private static Mesh GetMesh(Transform t)
        {
            if (t.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
            {
                return mf.sharedMesh;
            }
            if (t.TryGetComponent<SkinnedMeshRenderer>(out var smr) && smr.sharedMesh != null)
            {
                return smr.sharedMesh;
            }
            return null;
        }

        private void OnDestroy()
        {
            ReleaseSubSystem(_blade);
            ReleaseSubSystem(_hub);
            ReleaseLowRpmMaterials();

            if (_runtimeBladeBoundMesh != null && _runtimeBladeBoundMesh != _blade.BoundMesh)
            {
                Destroy(_runtimeBladeBoundMesh);
            }
        }

        private static void ReleaseSubSystemRenderTextures(SubSystemState state)
        {
            if (state.ColorRT != null)
            {
                state.ColorRT.Release();
                Destroy(state.ColorRT);
                state.ColorRT = null;
            }

            if (state.DepthRT != null)
            {
                state.DepthRT.Release();
                Destroy(state.DepthRT);
                state.DepthRT = null;
            }
        }

        private static void ReleaseSubSystem(SubSystemState state)
        {
            ReleaseSubSystemRenderTextures(state);

            if (state.SourceRuntimeMats != null)
            {
                for (int i = 0; i < state.SourceRuntimeMats.Length; i++)
                {
                    if (state.SourceRuntimeMats[i] != null)
                    {
                        Destroy(state.SourceRuntimeMats[i]);
                        state.SourceRuntimeMats[i] = null;
                    }
                }
                state.SourceRuntimeMats = null;
            }

            if (state.BoundRuntimeMat != null)
            {
                Destroy(state.BoundRuntimeMat);
                state.BoundRuntimeMat = null;
            }
        }
    }
}
