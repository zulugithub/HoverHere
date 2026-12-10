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
        private static readonly int TexScaleId = Shader.PropertyToID("_texScale");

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

        // low rpm materials
        private static readonly int AlphaClip = Shader.PropertyToID("_AlphaClip");

        private struct MaterialOverrideConfig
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
 private static readonly int RotorFadeId = Shader.PropertyToID("_RotorFade");
        private static readonly int DitherAlphaID = Shader.PropertyToID("_DitherAlpha");
        [Header("Low-RPM Dither Material")]
        [SerializeField] private Material lowRpmDitherMaterial;


        [Header("Bound Blur Material (Mat_RotorBlur)")]
        [Tooltip("Material using Custom/Bound_Hub_RotationBlurShader_URP (e.g. Mat_RotorBlur).")]
        [SerializeField] private Material boundBlurMaterial;
        [SerializeField] private Material rotorBlurSourceMaterial;
        [SerializeField] private int bladeBoundSortingOrder = 0;
        [SerializeField] private int hubBoundSortingOrder = 1;

        [Header("Layers & RenderTexture Sizes")]
        [SerializeField] private string captureLayerName = "RotorCapture";
        [Min(16)] [SerializeField] private int bladeTextureSize = 512;
        [Min(16)] [SerializeField] private int hubTextureSize = 256;
        [SerializeField] private RenderTextureFormat colorRTFormat = RenderTextureFormat.ARGBHalf;
        [SerializeField] private bool renderDepth = true;
        [SerializeField] private bool controlClipping = true;
        [SerializeField] private float clippingDivisor = 1.4f;

        [Header("Bound Deformation (BlurBoundaryGeometryDeform)")]
        [SerializeField] private float innerBoreRadius = 0.5f;
        [SerializeField] private float deformationChangeThreshold = 0.01f;

        [Header("Rotor Flight Parameters")]
        [SerializeField] public bool invertRotationDirection = false; 
        public float rpm = 550f;
        public float flap_A_deg = 0f;
        public float flap_B_deg = 0f;
        public float cone_angle_deg = 0f;
        public float blade_angle_deg = 8f;
        public float texScale = 1.0f;
        public bool automaticSpreading = true;

        [Header("RPM Fade Control")]
        [Min(0f)] public float rpmFadeStart = 150f;
        [Min(0f)] public float rpmFadeEnd = 500f;

        [Header("RPM Fade Initial Values (At/Below rpmFadeStart)")]
        [Range(0f, 360f)] public float initialBladeSpreadDeg = 30f;
        [Range(0f, 360f)] public float initialBladeSpreading = 30f;
        [Range(0.01f, 2f)] public float initialBladeSigma = 0.35f;
        [Range(0f, 1f)] public float initialBladeTransparency = 0.92f;

        [Range(0f, 360f)] public float initialHubSpreadDeg = 30f;
        [Range(0f, 360f)] public float initialHubSpreading = 30f;
        [Range(0.01f, 2f)] public float initialHubSigma = 0.35f;
        [Range(0f, 1f)] public float initialHubTransparency = 0.92f;

        [Header("Blade Capture & Blur Parameters (Fine-Tuned Target Values)")]
        [Range(2, 12)] public int bladeCount = 2;
        [Range(1, 128)] public int bladeSpreadSamples = 12;
        [Range(0f, 360f)] public float bladeSpreadDeg = 35f;
        [Range(0f, 360f)] public float bladeSpreading = 40f;
        [Range(0.01f, 2f)] public float bladeSigma = 0.35f;

        [Header("Blade Material Overrides")]
        public bool overrideBladeBaseColor = true;
        public Color bladeBaseColorOverride = new Color(0x95 / 255f, 0x95 / 255f, 0x95 / 255f, 1f);
        public bool overrideBladeMetallic = true;
        [Range(0f, 1f)] public float bladeMetallicOverride = 0.98f;
        public bool overrideBladeSmoothness = true;
        [Range(0f, 1f)] public float bladeSmoothnessOverride = 0.75f;
        public bool bladeSpecularHighlights = false;
        public bool bladeEnvironmentReflections = false;
        /// <summary>0 = opaque, 1 = transparent (applied to source/instanced materials).</summary>
        [Range(0f, 1f)] public float bladeTransparency = 0f;

        [Header("Hub Capture & Blur Parameters (Fine-Tuned Target Values)")]
        [Range(1, 12)] public int hubCount = 1;
        [Range(1, 128)] public int hubSpreadSamples = 1;
        [Range(0f, 360f)] public float hubSpreadDeg = 0f;
        [Range(0f, 360f)] public float hubSpreading = 40f;
        [Range(0.01f, 2f)] public float hubSigma = 0.35f;

        [Header("Hub Material Overrides")]
        public bool overrideHubBaseColor = true;
        public Color hubBaseColorOverride = new Color(0x95 / 255f, 0x95 / 255f, 0x95 / 255f, 1f);
        public bool overrideHubMetallic = true;
        [Range(0f, 1f)] public float hubMetallicOverride = 0.98f;
        public bool overrideHubSmoothness = true;
        [Range(0f, 1f)] public float hubSmoothnessOverride = 0.75f;
        public bool hubSpecularHighlights = false;
        public bool hubEnvironmentReflections = false;
        /// <summary>0 = opaque, 1 = transparent (applied to source/instanced materials).</summary>
        [Range(0f, 1f)] public float hubTransparency = 0f;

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
        //private float _maxBladeAxialDist;

        private float _lastCone = float.NaN;
        private float _lastBladeAngle = float.NaN;
        private float _lastFlapA = float.NaN;
        private float _lastFlapB = float.NaN;

        private float _rotorPhaseDeg;
        private float _nextDiagLogTime;
        private bool _initialized;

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
            Debug.Log(
                $"{property} = {mat.GetFloat(property)}"
            );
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
            Debug.Log(
                $"{property} = {mat.GetColor(property)}"
            );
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
            Debug.Log(
                $"{property} = {mat.GetTexture(property)}"
            );
        }
    }

    Debug.Log($"Render Queue: {mat.renderQueue}");
}

        // ############################################################################ 
        /// <summary>
        /// Step-method approximates a step function with a cubic polynominal
        /// ^ h          x1,h1   
        /// |            +________
        /// |           /        
        /// |          /          
        /// |---------+ 
        /// |          x0,h0
        /// 0-------------------------------------> x 
        /// </summary>
        /// <param name="x"></param>
        /// <param name="x0"></param>
        /// <param name="h0"></param>
        /// <param name="x1"></param>
        /// <param name="h1"></param>
        /// <returns></returns>
        // ############################################################################
        public static float Step(float x, float x0, float h0, float x1, float h1)
        {
            // x specifies the independen variable
            // x0 specifies the x value at which the step function begins
            // h0 specifies the value of the function before the step
            // x1 specifies the x value at which the step function ends
            // h1 specifies the value of the function after the step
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
        /// ^ h          x1,h1    x2,(h1)
        /// |            +-------+
        /// |           /         \
        /// |          /           +-------
        /// |---------+             x3,h3
        /// |          x0,h0       
        /// 0-------------------------------------> x
        /// </summary>
        /// <param name="x"></param>
        /// <param name="x0"></param>
        /// <param name="h0"></param>
        /// <param name="x1"></param>
        /// <param name="h1"></param>
        /// <param name="x2"></param>
        /// <param name="x3"></param>
        /// <param name="h3"></param>
        /// <returns></returns>
        // ############################################################################
        public static float Step(float x, float x0, float h0, float x1, float h1, float x2, float x3, float h3)
        {
            // x specifies the independen variable
            // x0 specifies the x value at which the first step function begins
            // h0 specifies the value of the function before the first step
            // x1 specifies the x value at which the first step function ends
            // h1 specifies the value of the function after the first step 
            // x2 specifies the x value at which the second step function begins 
            // h2 == h1
            // x3 specifies the x value at which the second function ends
            // h3 specifies the value of the function after the second step 

            // x0 < x1 < x2 < x3 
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
                        shadowCastingMode = ShadowCastingMode.Off,
                        receiveShadows = false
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

            // Farben
            CopyColorProperty(source, target, BaseColorNames);
            CopyColorProperty(source, target, EmissionColorNames);

            // Floats / Faktoren
            CopyFloatProperty(source, target, "metallicFactor");
            CopyFloatProperty(source, target, "roughnessFactor");
            CopyFloatProperty(source, target, "normalScale");
            CopyFloatProperty(source, target, "occlusionStrength");
            CopyFloatProperty(source, target, "alphaCutoff");

            // Texturen inkl. Scale & Offset
            CopyTextureWithTransform(source, target, BaseTextureNames);
            CopyTextureWithTransform(source, target, MetallicRoughnessTextureNames);
            CopyTextureWithTransform(source, target, NormalTextureNames);
            CopyTextureWithTransform(source, target, OcclusionTextureNames);
            CopyTextureWithTransform(source, target, EmissionTextureNames);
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

        private static void CopyTextureWithTransform(Material source, Material target, string[] candidates)
        {
            if (!TryFindFirstProperty(source, candidates, out string srcProp))
                return;

            Texture tex = source.GetTexture(srcProp);
            Vector2 scale = source.GetTextureScale(srcProp);
            Vector2 offset = source.GetTextureOffset(srcProp);

            if (TryFindFirstProperty(target, candidates, out string dstProp))
            {
                target.SetTexture(dstProp, tex);
                target.SetTextureScale(dstProp, scale);
                target.SetTextureOffset(dstProp, offset);
            }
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






        //private static void LogMaterialComparison(
        //    Material original,
        //    Material runtime)
        //{
        //    Debug.Log(
        //        $"ORIGINAL: {original.name}\n" +
        //        $"Shader: {original.shader.name}\n" +
        //        $"BaseColor: {original.GetColor("_BaseColor")}\n" +
        //        $"BaseMap: {original.GetTexture("_BaseMap")}"
        //    );
        //
        //    Debug.Log(
        //        $"RUNTIME: {runtime.name}\n" +
        //        $"Shader: {runtime.shader.name}\n" +
        //        $"BaseColor: {runtime.GetColor("_BaseColor")}\n" +
        //        $"BaseMap: {runtime.GetTexture("_BaseMap")}\n" +
        //        $"DitherAlpha: {runtime.GetFloat("_DitherAlpha")}"
        //    );
        //}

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
                            Debug.LogError("Low RPM Dither Material is missing!",this );
                            continue;
                        }

                        runtime[i] = new Material(lowRpmDitherMaterial)
                        {
                            name = originals[i].name + "_LowRPM_Dither_Runtime"
                        };

                        CopyPBRProperties(originals[i], runtime[i]);
                        // LogMaterialComparison(originals[i], runtime[i]);
                        runtime[i].SetFloat("_AlphaClip", 1f);
                        runtime[i].SetFloat(DitherAlphaID, 1f);
                    }

                    _lowRpmRendererStates.Add(new LowRpmRendererState
                    {
                        Renderer = renderer,
                        OriginalMaterials = originals,
                        RuntimeMaterials = runtime
                    });

                    LogPBRGraphProperties(
                        _lowRpmRendererStates[0].OriginalMaterials[0]
                    );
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

                    // Debug.Log(
                    //     $"LOW RPM DITHER: {mat.name}\n" +
                    //     $"Shader: {mat.shader.name}\n" +
                    //     $"DitherAlpha: {mat.GetFloat(DitherAlphaID):F3}\n" +
                    //     $"AlphaClip: {mat.GetFloat(AlphaClip):F1}\n" +
                    //     $"RenderQueue: {mat.renderQueue}"
                    // );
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
        /// to <paramref name="targetParams"/> (at/above <paramref name="rpmFadeEnd"/>) using <c>Helper.Step</c>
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

        private MaterialOverrideConfig GetBladeMaterialConfig(float effectiveTransparency) => new MaterialOverrideConfig
        {
            OverrideBaseColor = overrideBladeBaseColor,
            BaseColor = bladeBaseColorOverride,
            OverrideMetallic = overrideBladeMetallic,
            Metallic = bladeMetallicOverride,
            OverrideSmoothness = overrideBladeSmoothness,
            Smoothness = bladeSmoothnessOverride,
            SpecularHighlights = bladeSpecularHighlights,
            EnvironmentReflections = bladeEnvironmentReflections,
            Transparency = effectiveTransparency
        };

        private MaterialOverrideConfig GetHubMaterialConfig(float effectiveTransparency) => new MaterialOverrideConfig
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
                GetBladeMaterialConfig(activeParams.BladeTransparency)
            );

            bool hubOk = SetupSubSystem(
                _hub,
                blurRoot,
                hubName,
                hubBoundName,
                hubTextureSize,
                hubBoundSortingOrder,
                hubCapacity,
                GetHubMaterialConfig(activeParams.HubTransparency)
            );

            //LogFoundObjects(helicoptersAvailable, heliTransform, blurRoot);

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
            MaterialOverrideConfig matConfig)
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
            Material boundTemplate = boundBlurMaterial != null ? boundBlurMaterial : state.BoundRenderer.sharedMaterial;
            state.BoundRuntimeMat = boundTemplate != null ? new Material(boundTemplate) { name = $"{boundTemplate.name}_{bndName}" } : null;
            if (state.BoundRuntimeMat != null)
            {
                state.BoundRenderer.sharedMaterial = state.BoundRuntimeMat;
            }

            Material[] origMats = state.SourceRenderer.sharedMaterials;
            int matCount = Mathf.Max(1, origMats != null ? origMats.Length : 1);
            state.SourceRuntimeMats = new Material[matCount];
            for (int i = 0; i < matCount; i++)
            {
                Material orig = (origMats != null && i < origMats.Length) ? origMats[i] : null;
                state.SourceRuntimeMats[i] = ConvertSourceMaterialForTransparency(
                    orig,
                    $"{srcName}_RuntimeMat_{i}",
                    enableInstancing: true,
                    matConfig
                );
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
            urpData.renderShadows = false;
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
            float rotationDirection = invertRotationDirection ? -1f : 1f;
            _rotorPhaseDeg = Mathf.Repeat(_rotorPhaseDeg + rpm * rotationDirection * 6f * dt, 360f );

            RotorBlurFadeParameters targetParams = GetTargetFadeParameters();
            RotorBlurFadeParameters activeParams;
            RotorBlurFadeParameters initialParams = GetInitialFadeParameters();
            EvaluateRpmFadedParameters(targetParams, initialParams, rpm, rpmFadeStart, rpmFadeEnd, out activeParams);
    

            float activeBladeSpreading = automaticSpreading
                ? CalculateSpreading(rpm, bladeCount, dt)
                : activeParams.BladeSpreading;

            float activeHubSpreading = automaticSpreading
                ? CalculateSpreading(rpm, hubCount, dt)
                : activeParams.HubSpreading;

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

        private void UpdateLowRpmVisibility( in RotorBlurFadeParameters activeParams)
        {
            float absRpm = Mathf.Abs(rpm);

            float lowThreshold = lowRpmGeometryThreshold; // e g. 50 RPM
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
            _sharedCaptureCam.targetTexture = null;
            _sharedCaptureCam.cullingMask = _captureLayer >= 0 ? (1 << _captureLayer) : 0;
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
                    receiveShadows = false
                };

                Graphics.RenderMeshInstanced(rp, state.SourceMesh, subMesh, state.Matrices, instanceCount);
            }

            _sharedCaptureCam.targetTexture = state.ColorRT;
            _sharedCaptureCam.Render();

            if (renderDepth && !bypassDepthTexture && state.DepthRT != null)
            {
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
            mat.SetFloat(TexScaleId, texScale);
        }

        private void LogProjectionDebug(
            float activeBladeSpreading,
            float activeHubSpreading,
            in RotorBlurFadeParameters activeParams)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[{nameof(RotorBlurController)}] ProjDebug (rpm={rpm:F1}, bladeSpread={activeBladeSpreading:F2}, hubSpread={activeHubSpreading:F2}, bladeSigma={activeParams.BladeSigma:F2}, hubSigma={activeParams.HubSigma:F2}, bladeTransp={activeParams.BladeTransparency:F2}, hubTransp={activeParams.HubTransparency:F2}, texScale={texScale:F2}, bypassDepth={bypassDepthTexture}):");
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
                float baseAzimuth = _rotorPhaseDeg + b * stepPerElement;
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
            //_maxBladeAxialDist = 0f; 
            //float maxBladeAxialDist = 0f;
            //float minBladeAxialDist = 0f;

            for (int i = 0; i < count; i++)
            {
                Vector3 v = _baseBladeBoundVerts[i];
                float r = new Vector2(v.x, v.z).magnitude;
                if (r > _maxBladeRadialDist)
                {
                    _maxBladeRadialDist = r;
                }
                //if (v.y > maxBladeAxialDist)
                //{
                //    maxBladeAxialDist = v.y;
                //}
                //if (v.y < minBladeAxialDist)
                //{
                //    minBladeAxialDist = v.y;
                //}
            }
            // _maxBladeAxialDist = maxBladeAxialDist - minBladeAxialDist;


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

        private Material ConvertSourceMaterialForTransparency(
            Material original,
            string runtimeName,
            bool enableInstancing,
            MaterialOverrideConfig config)
        {
            if (rotorBlurSourceMaterial == null)
            {
                Debug.LogError("Rotor blur source material is missing!", this);
                return null;
            }

            Material mat = new Material(rotorBlurSourceMaterial)
            {
                name = runtimeName,
                enableInstancing = enableInstancing
            }; 

            // Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            // Shader fallback = urpLit != null ? urpLit : Shader.Find("Sprites/Default");

            // Material mat = new Material(fallback)
            // {
            //     name = runtimeName
            // }; 

            if (original != null)
            {
                Texture tex = null;
                if (original.HasProperty("_BaseMap") && original.GetTexture("_BaseMap") != null)
                    tex = original.GetTexture("_BaseMap");
                else if (original.HasProperty("_MainTex") && original.GetTexture("_MainTex") != null)
                    tex = original.GetTexture("_MainTex");
                else if (original.HasProperty("baseColorTexture") && original.GetTexture("baseColorTexture") != null)
                    tex = original.GetTexture("baseColorTexture");

                if (tex != null && mat.HasProperty(BaseMapId))
                {
                    mat.SetTexture(BaseMapId, tex);
                }
            }

            if (mat.HasProperty(SurfaceId))  mat.SetFloat(SurfaceId, 1f);
            if (mat.HasProperty(BlendId))    mat.SetFloat(BlendId, 0f);
            if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(ZWriteId))   mat.SetFloat(ZWriteId, 0f);
            mat.SetOverrideTag("RenderType", "Transparent");

            mat.renderQueue = (int)RenderQueue.Transparent;

            // Explicit shader keyword configuration
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");

            // Ensure the material is transparent
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("ShadowCaster", false);


            if (enableInstancing)
            {
                mat.enableInstancing = true;
            }

            ApplyMaterialOverrideConfig(mat, original, config);

            // DEBUG: Inspect actual runtime material configuration
            Debug.Log(
                $"ROTOR MATERIAL DEBUG: {mat.name}\n" +
                $"Shader: {(mat.shader != null ? mat.shader.name : "NULL")}\n" +
                $"Surface: {(mat.HasProperty("_Surface") ? mat.GetFloat("_Surface").ToString() : "MISSING")}\n" +
                $"Blend: {(mat.HasProperty("_Blend") ? mat.GetFloat("_Blend").ToString() : "MISSING")}\n" +
                $"ZWrite: {(mat.HasProperty("_ZWrite") ? mat.GetFloat("_ZWrite").ToString() : "MISSING")}\n" +
                $"RenderQueue: {mat.renderQueue}\n" +
                $"Transparent Keyword: {mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")}\n" +
                $"BaseColor: {(mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").ToString() : "MISSING")}"
            );

            return mat;
        }

        private static void ApplyMaterialOverrideConfig(Material mat, Material original, MaterialOverrideConfig config)
        {
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty(BaseColorId))
            {
                Color col;
                if (config.OverrideBaseColor)
                {
                    col = config.BaseColor;
                }
                else if (original != null && original.HasProperty("_BaseColor"))
                {
                    col = original.GetColor("_BaseColor");
                }
                else if (original != null && original.HasProperty("_Color"))
                {
                    col = original.GetColor("_Color");
                }
                else if (original != null && original.HasProperty("baseColorFactor"))
                {
                    col = original.GetColor("baseColorFactor");
                }
                else
                {
                    col = Color.white;
                }

                col.a = Mathf.Clamp01(1f - config.Transparency);
                mat.SetColor(BaseColorId, col);
            }

            if (mat.HasProperty(MetallicId))
            {
                float metallic = config.OverrideMetallic
                    ? config.Metallic
                    : (original != null && original.HasProperty("_Metallic") ? original.GetFloat("_Metallic") : 0f);
                mat.SetFloat(MetallicId, Mathf.Clamp01(metallic));
            }

            if (mat.HasProperty(SmoothnessId))
            {
                float smoothness;
                if (config.OverrideSmoothness)
                {
                    smoothness = config.Smoothness;
                }
                else if (original != null && original.HasProperty("_Smoothness"))
                {
                    smoothness = original.GetFloat("_Smoothness");
                }
                else if (original != null && original.HasProperty("_Glossiness"))
                {
                    smoothness = original.GetFloat("_Glossiness");
                }
                else
                {
                    smoothness = 0.5f;
                }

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

        private void ApplyMaterialSettings(float effectiveBladeTransparency, float effectiveHubTransparency)
        {
            ApplyToMaterialArray(
                _blade.SourceRuntimeMats,
                _blade.SourceRenderer != null ? _blade.SourceRenderer.sharedMaterials : null,
                GetBladeMaterialConfig(effectiveBladeTransparency)
            );
            ApplyToMaterialArray(
                _hub.SourceRuntimeMats,
                _hub.SourceRenderer != null ? _hub.SourceRenderer.sharedMaterials : null,
                GetHubMaterialConfig(effectiveHubTransparency)
            );
        }

        private static void ApplyToMaterialArray(Material[] runtimeMats, Material[] origMats, MaterialOverrideConfig config)
        {
            if (runtimeMats == null)
            {
                return;
            }

            for (int i = 0; i < runtimeMats.Length; i++)
            {
                Material orig = (origMats != null && i < origMats.Length) ? origMats[i] : null;
                ApplyMaterialOverrideConfig(runtimeMats[i], orig, config);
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

        // private void LogFoundObjects(Transform root, Transform heli, Transform blurRoot)
        // {
        //     if (!logFoundObjects)
        //     {
        //         return;
        //     }
        // 
        //     var sb = new StringBuilder();
        //     sb.AppendLine($"[{nameof(RotorBlurController)}] Found objects:");
        //     sb.AppendLine($"  - Root: '{root.name}'");
        //     sb.AppendLine($"  - Helicopter: '{heli.name}'");
        //     sb.AppendLine($"  - BlurRoot: '{blurRoot.name}'");
        //     sb.AppendLine($"  - Blade Source: '{bladeName}' -> {(_blade.SourceMesh != null ? _blade.SourceMesh.name : "NONE")}");
        //     sb.AppendLine($"  - Blade Bound:  '{bladeBoundName}' -> {(_blade.BoundMesh != null ? _blade.BoundMesh.name : "NONE")}");
        //     sb.AppendLine($"  - Hub Source:   '{hubName}' -> {(_hub.SourceMesh != null ? _hub.SourceMesh.name : "NONE")}");
        //     sb.AppendLine($"  - Hub Bound:    '{hubBoundName}' -> {(_hub.BoundMesh != null ? _hub.BoundMesh.name : "NONE")}");
        //     Debug.Log(sb.ToString().TrimEnd(), this);
        // }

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