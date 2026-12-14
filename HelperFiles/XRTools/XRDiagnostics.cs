#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using UnityEngine.XR.Management;

// Runtime XR / URP diagnostics. Installs itself, no scene changes needed.
//   F9  : dump cameras, URP asset, XR loader, display and render-pass state to the console
//   F10 : toggle every RotorBlurController (isolates the rotor-blur capture camera)
//   F6  : toggle URP MSAA (asset value <-> off)
//   F7  : cycle URP render scale 1 -> 0.5 -> 0.25 -> 1 (scales the XR eye textures)
//   F8  : toggle post-processing on the main camera
//   F11 : toggle shadows on the main camera
//   F3  : toggle all UI canvases
//   F4  : cycle main camera test: normal -> clear to magenta + render nothing -> clear to magenta + render scene
//   F2  : step through layers, rendering only that layer over a magenta clear (past the last layer: back to normal)
//   Insert : toggle URP's use of the runtime's XR visibility/occlusion meshes (off = full-screen draws)
// URP asset values changed by F6/F7 are restored when play mode ends.
// A dump is also written automatically 1 s and 5 s after the XR display starts running.
public class XRDiagnostics : MonoBehaviour
{
    const float k_PollInterval = 0.5f;
    static readonly float[] k_DumpDelaysAfterXRStart = { 1f, 5f };
    static readonly float[] k_RenderScaleSteps = { 1f, 0.5f, 0.25f };

    static XRDiagnostics s_Instance;

    readonly List<XRDisplaySubsystem> m_Displays = new List<XRDisplaySubsystem>();
    readonly StringBuilder m_Sb = new StringBuilder(4096);

    float m_NextPoll;
    float m_XRStartTime;
    int m_NextScheduledDump;
    int m_RenderScaleStep;
    bool m_XRWasRunning;
    bool m_RotorBlurEnabled = true;
    bool m_PostProcessingEnabled = true;
    bool m_ShadowsEnabled = true;
    bool m_CanvasesEnabled = true;
    bool m_XRMasksDisabled;
    int m_ClearTestMode;
    int m_IsolatedLayer = -1;
    bool m_CameraOriginalsSaved;
    CameraClearFlags m_OriginalClearFlags;
    Color m_OriginalBackground;
    int m_OriginalCullingMask;

    UniversalRenderPipelineAsset m_ModifiedAsset;
    int m_OriginalMsaa;
    float m_OriginalRenderScale;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (s_Instance != null)
            return;

        var go = new GameObject("XRDiagnostics");
        DontDestroyOnLoad(go);
        s_Instance = go.AddComponent<XRDiagnostics>();
        Debug.Log("[XRDiagnostics] F9 dump, F10 RotorBlur, F6 MSAA, F7 render scale, F8 post-processing, F11 shadows, F3 UI canvases, F4 clear/cull test, F2 layer isolation, Insert XR masks");
    }

    void OnDestroy()
    {
        if (m_ModifiedAsset != null)
        {
            m_ModifiedAsset.msaaSampleCount = m_OriginalMsaa;
            m_ModifiedAsset.renderScale = m_OriginalRenderScale;
        }
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.f9Key.wasPressedThisFrame)
                Dump("manual (F9)");
            if (keyboard.f10Key.wasPressedThisFrame)
                ToggleRotorBlur();
            if (keyboard.f6Key.wasPressedThisFrame)
                ToggleMsaa();
            if (keyboard.f7Key.wasPressedThisFrame)
                CycleRenderScale();
            if (keyboard.f8Key.wasPressedThisFrame)
                TogglePostProcessing();
            if (keyboard.f11Key.wasPressedThisFrame)
                ToggleShadows();
            if (keyboard.f3Key.wasPressedThisFrame)
                ToggleCanvases();
            if (keyboard.f4Key.wasPressedThisFrame)
                CycleClearTest();
            if (keyboard.f2Key.wasPressedThisFrame)
                CycleIsolatedLayer();
            if (keyboard.insertKey.wasPressedThisFrame)
                ToggleXRMasks();
        }

        if (Time.unscaledTime >= m_NextPoll)
        {
            m_NextPoll = Time.unscaledTime + k_PollInterval;
            bool running = IsXRDisplayRunning();
            if (running && !m_XRWasRunning)
            {
                m_XRStartTime = Time.unscaledTime;
                m_NextScheduledDump = 0;
                Debug.Log("[XRDiagnostics] XR display started running");
            }
            m_XRWasRunning = running;
        }

        if (m_XRWasRunning && m_NextScheduledDump < k_DumpDelaysAfterXRStart.Length &&
            Time.unscaledTime - m_XRStartTime >= k_DumpDelaysAfterXRStart[m_NextScheduledDump])
        {
            Dump("XR start + " + k_DumpDelaysAfterXRStart[m_NextScheduledDump] + " s");
            m_NextScheduledDump++;
        }
    }

    bool IsXRDisplayRunning()
    {
        m_Displays.Clear();
        SubsystemManager.GetSubsystems(m_Displays);
        for (int i = 0; i < m_Displays.Count; i++)
        {
            if (m_Displays[i].running)
                return true;
        }
        return false;
    }

    void ToggleRotorBlur()
    {
        m_RotorBlurEnabled = !m_RotorBlurEnabled;
        int count = 0;
        foreach (MonoBehaviour behaviour in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
        {
            if (behaviour.GetType().Name != "RotorBlurController" || !behaviour.gameObject.scene.IsValid())
                continue;
            behaviour.enabled = m_RotorBlurEnabled;
            count++;
        }
        Debug.Log("[XRDiagnostics] RotorBlurController enabled=" + m_RotorBlurEnabled + " (" + count + " instances)");
    }

    bool TryRememberAsset(out UniversalRenderPipelineAsset urp)
    {
        urp = UniversalRenderPipeline.asset;
        if (urp == null)
            return false;

        if (m_ModifiedAsset == null)
        {
            m_ModifiedAsset = urp;
            m_OriginalMsaa = urp.msaaSampleCount;
            m_OriginalRenderScale = urp.renderScale;
        }
        return urp == m_ModifiedAsset;
    }

    void ToggleMsaa()
    {
        if (!TryRememberAsset(out UniversalRenderPipelineAsset urp))
            return;
        urp.msaaSampleCount = urp.msaaSampleCount == 1 ? m_OriginalMsaa : 1;
        Debug.Log("[XRDiagnostics] URP MSAA = " + urp.msaaSampleCount);
    }

    void CycleRenderScale()
    {
        if (!TryRememberAsset(out UniversalRenderPipelineAsset urp))
            return;
        m_RenderScaleStep = (m_RenderScaleStep + 1) % k_RenderScaleSteps.Length;
        urp.renderScale = m_OriginalRenderScale * k_RenderScaleSteps[m_RenderScaleStep];
        Debug.Log("[XRDiagnostics] URP renderScale = " + urp.renderScale);
    }

    void TogglePostProcessing()
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.TryGetComponent(out UniversalAdditionalCameraData data))
            return;
        m_PostProcessingEnabled = !m_PostProcessingEnabled;
        data.renderPostProcessing = m_PostProcessingEnabled;
        Debug.Log("[XRDiagnostics] main camera post-processing = " + m_PostProcessingEnabled);
    }

    void ToggleShadows()
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.TryGetComponent(out UniversalAdditionalCameraData data))
            return;
        m_ShadowsEnabled = !m_ShadowsEnabled;
        data.renderShadows = m_ShadowsEnabled;
        Debug.Log("[XRDiagnostics] main camera shadows = " + m_ShadowsEnabled);
    }

    void ToggleXRMasks()
    {
        if (!XRSettings.enabled)
        {
            Debug.Log("[XRDiagnostics] XR is not enabled, press Insert again once XR is running");
            return;
        }
        m_XRMasksDisabled = !m_XRMasksDisabled;
        XRSRPSettings.useVisibilityMesh = !m_XRMasksDisabled;
        XRSRPSettings.occlusionMeshScale = m_XRMasksDisabled ? 0f : 1f;
        Debug.Log("[XRDiagnostics] XR visibility/occlusion meshes " + (m_XRMasksDisabled ? "DISABLED" : "enabled")
                  + " (useVisibilityMesh " + XRSRPSettings.useVisibilityMesh + ", occlusionMeshScale " + XRSRPSettings.occlusionMeshScale + ")");
    }

    void ToggleCanvases()
    {
        m_CanvasesEnabled = !m_CanvasesEnabled;
        int count = 0;
        foreach (Canvas canvas in Resources.FindObjectsOfTypeAll<Canvas>())
        {
            if (!canvas.gameObject.scene.IsValid() || !canvas.isRootCanvas)
                continue;
            canvas.enabled = m_CanvasesEnabled;
            count++;
        }
        Debug.Log("[XRDiagnostics] root canvases enabled = " + m_CanvasesEnabled + " (" + count + ")");
    }

    bool TryGetTestCamera(out Camera cam)
    {
        cam = Camera.main;
        if (cam == null)
            return false;

        if (!m_CameraOriginalsSaved)
        {
            m_OriginalClearFlags = cam.clearFlags;
            m_OriginalBackground = cam.backgroundColor;
            m_OriginalCullingMask = cam.cullingMask;
            m_CameraOriginalsSaved = true;
        }
        return true;
    }

    void ApplyCameraTest(Camera cam)
    {
        if (m_IsolatedLayer < 0 && m_ClearTestMode == 0)
        {
            cam.clearFlags = m_OriginalClearFlags;
            cam.backgroundColor = m_OriginalBackground;
            cam.cullingMask = m_OriginalCullingMask;
            Debug.Log("[XRDiagnostics] camera test: normal");
            return;
        }

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.magenta;
        if (m_IsolatedLayer >= 0)
        {
            cam.cullingMask = 1 << m_IsolatedLayer;
            Debug.Log("[XRDiagnostics] camera test: magenta clear, only layer " + m_IsolatedLayer + " '" + LayerMask.LayerToName(m_IsolatedLayer) + "'");
        }
        else if (m_ClearTestMode == 1)
        {
            cam.cullingMask = 0;
            Debug.Log("[XRDiagnostics] camera test: magenta clear, render nothing");
        }
        else
        {
            cam.cullingMask = m_OriginalCullingMask;
            Debug.Log("[XRDiagnostics] camera test: magenta clear, render scene");
        }
    }

    void CycleClearTest()
    {
        if (!TryGetTestCamera(out Camera cam))
            return;
        m_IsolatedLayer = -1;
        m_ClearTestMode = (m_ClearTestMode + 1) % 3;
        ApplyCameraTest(cam);
    }

    void CycleIsolatedLayer()
    {
        if (!TryGetTestCamera(out Camera cam))
            return;
        int layer = m_IsolatedLayer;
        do
        {
            layer++;
        }
        while (layer < 32 && string.IsNullOrEmpty(LayerMask.LayerToName(layer)));
        m_IsolatedLayer = layer < 32 ? layer : -1;
        m_ClearTestMode = 0;
        ApplyCameraTest(cam);
    }

    void Dump(string reason)
    {
        StringBuilder sb = m_Sb;
        sb.Clear();
        sb.Append("[XRDiagnostics] ===== ").Append(reason).Append(", frame ").Append(Time.frameCount).AppendLine(" =====");
        AppendPlatform(sb);
        AppendPipeline(sb);
        AppendXR(sb);
        AppendCameras(sb);
        Debug.Log(sb.ToString());
    }

    static void AppendPlatform(StringBuilder sb)
    {
        sb.Append("Unity ").Append(Application.unityVersion).Append(", ").Append(SystemInfo.graphicsDeviceType)
          .Append(", screen ").Append(Screen.width).Append('x').Append(Screen.height).Append(' ').Append(Screen.fullScreenMode)
          .Append(", vSync ").Append(QualitySettings.vSyncCount).AppendLine();
        sb.Append("GPU '").Append(SystemInfo.graphicsDeviceName).Append("' ").Append(SystemInfo.graphicsMemorySize).Append(" MB")
          .Append(", frame ").Append((Time.smoothDeltaTime * 1000f).ToString("F1")).Append(" ms (")
          .Append((1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f)).ToString("F0")).AppendLine(" fps)");
        sb.Append("HDR display output (main window): available ").Append(HDROutputSettings.main.available)
          .Append(", active ").Append(HDROutputSettings.main.active).AppendLine();
        int quality = QualitySettings.GetQualityLevel();
        sb.Append("Quality level ").Append(quality).Append(" '").Append(QualitySettings.names[quality]).AppendLine("'");
    }

    static void AppendPipeline(StringBuilder sb)
    {
        RenderPipelineAsset current = GraphicsSettings.currentRenderPipeline;
        sb.Append("Render pipeline asset: ").AppendLine(current != null ? current.name : "Built-in");

        UniversalRenderPipelineAsset urp = UniversalRenderPipeline.asset;
        if (urp == null)
            return;

        sb.Append("  URP: MSAA ").Append(urp.msaaSampleCount)
          .Append(", renderScale ").Append(urp.renderScale)
          .Append(", HDR ").Append(urp.supportsHDR)
          .Append(", opaqueTexture ").Append(urp.supportsCameraOpaqueTexture)
          .Append(", depthTexture ").Append(urp.supportsCameraDepthTexture)
          .Append(", shadowMap ").Append(urp.mainLightShadowmapResolution)
          .Append(", cascades ").Append(urp.shadowCascadeCount)
          .Append(", shadowDistance ").Append(urp.shadowDistance)
          .Append(", colorGrading ").Append(urp.colorGradingMode).AppendLine();
    }

    void AppendXR(StringBuilder sb)
    {
        XRGeneralSettings general = XRGeneralSettings.Instance;
        XRManagerSettings manager = general != null ? general.Manager : null;
        if (manager == null)
        {
            sb.AppendLine("XR manager: none");
        }
        else
        {
            sb.Append("XR manager: initialized ").Append(manager.isInitializationComplete)
              .Append(", active loader ").AppendLine(manager.activeLoader != null ? manager.activeLoader.GetType().Name : "NONE");
        }

        sb.Append("XRSettings: enabled ").Append(XRSettings.enabled)
          .Append(", deviceActive ").Append(XRSettings.isDeviceActive)
          .Append(", device '").Append(XRSettings.loadedDeviceName)
          .Append("', eyeTexture ").Append(XRSettings.eyeTextureWidth).Append('x').Append(XRSettings.eyeTextureHeight)
          .Append(", eyeTextureScale ").Append(XRSettings.eyeTextureResolutionScale)
          .Append(", viewportScale ").Append(XRSettings.renderViewportScale).AppendLine();
        sb.Append("SRP XR masks: useVisibilityMesh ").Append(XRSRPSettings.useVisibilityMesh)
          .Append(", occlusionMeshScale ").Append(XRSRPSettings.occlusionMeshScale).AppendLine();

        Camera mainCamera = Camera.main;
        m_Displays.Clear();
        SubsystemManager.GetSubsystems(m_Displays);
        sb.Append("XR displays: ").AppendLine(m_Displays.Count.ToString());
        foreach (XRDisplaySubsystem display in m_Displays)
        {
            int passCount = display.GetRenderPassCount();
            sb.Append("  display running ").Append(display.running)
              .Append(", textureLayout ").Append(display.textureLayout)
              .Append(", renderScale ").Append(display.scaleOfAllRenderTargets)
              .Append(", viewportScale ").Append(display.scaleOfAllViewports)
              .Append(", mirrorBlitMode ").Append(display.GetPreferredMirrorBlitMode())
              .Append(", renderPasses ").Append(passCount).AppendLine();

            for (int i = 0; i < passCount; i++)
            {
                display.GetRenderPass(i, out XRDisplaySubsystem.XRRenderPass pass);
                RenderTextureDescriptor desc = pass.renderTargetDesc;
                int viewCount = pass.GetRenderParameterCount();
                sb.Append("    pass ").Append(i).Append(": target ").Append(desc.width).Append('x').Append(desc.height)
                  .Append(' ').Append(desc.dimension).Append(" slices ").Append(desc.volumeDepth)
                  .Append(" msaa ").Append(desc.msaaSamples).Append(' ').Append(desc.graphicsFormat)
                  .Append(", views ").Append(viewCount).AppendLine();

                if (mainCamera == null)
                    continue;

                for (int j = 0; j < viewCount; j++)
                {
                    pass.GetRenderParameter(mainCamera, j, out XRDisplaySubsystem.XRRenderParameter parameter);
                    Matrix4x4 projection = parameter.projection;
                    float left = Mathf.Atan((projection[0, 2] - 1f) / projection[0, 0]) * Mathf.Rad2Deg;
                    float right = Mathf.Atan((projection[0, 2] + 1f) / projection[0, 0]) * Mathf.Rad2Deg;
                    float bottom = Mathf.Atan((projection[1, 2] - 1f) / projection[1, 1]) * Mathf.Rad2Deg;
                    float top = Mathf.Atan((projection[1, 2] + 1f) / projection[1, 1]) * Mathf.Rad2Deg;
                    sb.Append("      view ").Append(j).Append(": slice ").Append(parameter.textureArraySlice)
                      .Append(", viewport ").Append(parameter.viewport)
                      .Append(", frustum angles L ").Append(left.ToString("F1")).Append(" R ").Append(right.ToString("F1"))
                      .Append(" B ").Append(bottom.ToString("F1")).Append(" T ").Append(top.ToString("F1"))
                      .Append(", visibleMesh ").Append(DescribeMesh(parameter.visibleMesh))
                      .Append(", occlusionMesh ").Append(DescribeMesh(parameter.occlusionMesh)).AppendLine();
                }
            }
        }
    }

    static string DescribeMesh(Mesh mesh)
    {
        if (mesh == null)
            return "none";

        var sb = new StringBuilder();
        sb.Append(mesh.vertexCount).Append(" verts");
        if (mesh.subMeshCount > 0)
            sb.Append(", ").Append(mesh.GetIndexCount(0) / 3).Append(" tris");
        if (mesh.isReadable && mesh.vertexCount <= 12)
        {
            sb.Append(" [");
            foreach (Vector3 vertex in mesh.vertices)
                sb.Append('(').Append(vertex.x.ToString("F2")).Append(',').Append(vertex.y.ToString("F2")).Append(") ");
            sb.Append(']');
        }
        return sb.ToString();
    }

    static void AppendCameras(StringBuilder sb)
    {
        sb.AppendLine("Cameras (scene cameras only):");
        foreach (Camera cam in Resources.FindObjectsOfTypeAll<Camera>())
        {
            if (!cam.gameObject.scene.IsValid())
                continue;

            RenderTexture target = cam.targetTexture;
            sb.Append("  '").Append(cam.name).Append("' type ").Append(cam.cameraType)
              .Append(", active ").Append(cam.isActiveAndEnabled)
              .Append(", targetTexture ").Append(target != null ? target.name + " " + target.width + "x" + target.height + " " + target.dimension : "NULL")
              .Append(", targetDisplay ").Append(cam.targetDisplay)
              .Append(", stereoTargetEye ").Append(cam.stereoTargetEye)
              .Append(", stereoEnabled ").Append(cam.stereoEnabled)
              .Append(", depth ").Append(cam.depth)
              .Append(", rect ").Append(cam.rect)
              .Append(", HDR ").Append(cam.allowHDR)
              .Append(", MSAA ").Append(cam.allowMSAA);

            if (cam.TryGetComponent(out UniversalAdditionalCameraData data))
            {
                sb.Append(", URP renderType ").Append(data.renderType);
                if (data.renderType == CameraRenderType.Base && data.cameraStack != null)
                    sb.Append(" stack ").Append(data.cameraStack.Count);
                sb.Append(", postProcessing ").Append(data.renderPostProcessing)
                  .Append(", allowXR ").Append(data.allowXRRendering);
            }
            sb.AppendLine();
        }
    }
}
#endif
