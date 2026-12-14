#if UNITY_EDITOR 
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Builds Assets/Scenes/XRTest.unity: HoverHere's own Main Camera setup (copied from Main.unity) with a
// few cubes and nothing else, to tell project-level XR problems from scene-content problems.
public static class XRTestSceneBuilder
{
    const string k_MainScenePath = "Assets/Scenes/Main.unity";
    const string k_TestScenePath = "Assets/Scenes/XRTest.unity";
    const string k_MaterialFolder = "Assets/Scenes/XRTest_Materials";

    [MenuItem("HoverHere/Create XR Test Scene")]
    static void Create()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SceneManager.SetActiveScene(testScene);

        var origin = new GameObject("XR Origin (VR)");
        var offset = new GameObject("Camera Offset");
        offset.transform.SetParent(origin.transform, false);
        offset.transform.localPosition = new Vector3(0f, 1.5f, 0f);

        GameObject cameraObject = CreateCamera();
        cameraObject.transform.SetParent(offset.transform, false);

        CreateLight();
        CreateWorld();
        new GameObject("XRTest").AddComponent<XRTestToggle>();

        EditorSceneManager.SaveScene(testScene, k_TestScenePath);
        Debug.Log("[XRTestSceneBuilder] Created " + k_TestScenePath + ". Press Play, then X to start XR (F9 = XRDiagnostics dump).");
    }

    static GameObject CreateCamera()
    {
        var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
        Camera camera = cameraObject.AddComponent<Camera>();
        UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();

        Scene mainScene = EditorSceneManager.OpenScene(k_MainScenePath, OpenSceneMode.Additive);
        Camera source = FindMainCamera(mainScene);
        if (source != null)
        {
            UnityEditorInternal.ComponentUtility.CopyComponent(source);
            UnityEditorInternal.ComponentUtility.PasteComponentValues(camera);

            UniversalAdditionalCameraData sourceData = source.GetComponent<UniversalAdditionalCameraData>();
            if (sourceData != null)
            {
                UnityEditorInternal.ComponentUtility.CopyComponent(sourceData);
                UnityEditorInternal.ComponentUtility.PasteComponentValues(cameraData);
            }

            foreach (Component component in source.GetComponents<Component>())
            {
                if (component == null || component is Transform || component is Camera || component is UniversalAdditionalCameraData)
                    continue;
                UnityEditorInternal.ComponentUtility.CopyComponent(component);
                UnityEditorInternal.ComponentUtility.PasteComponentAsNew(cameraObject);
            }
            Debug.Log("[XRTestSceneBuilder] Copied camera components from " + k_MainScenePath);
        }
        else
        {
            Debug.LogWarning("[XRTestSceneBuilder] Main Camera not found in " + k_MainScenePath + ", using a default camera.");
            cameraObject.AddComponent<AudioListener>();
        }
        EditorSceneManager.CloseScene(mainScene, true);

        foreach (Behaviour behaviour in cameraObject.GetComponents<Behaviour>())
            behaviour.enabled = true;

        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.05f, 0.1f, 0.3f);
        camera.cullingMask = ~0;
        return cameraObject;
    }

    static Camera FindMainCamera(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
            {
                if (camera.CompareTag("MainCamera"))
                    return camera;
            }
        }
        return null;
    }

    static void CreateLight()
    {
        var lightObject = new GameObject("Directional Light");
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.sun = light;
    }

    static void CreateWorld()
    {
        if (!AssetDatabase.IsValidFolder(k_MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Scenes", "XRTest_Materials");

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(5f, 1f, 5f);
        ground.GetComponent<Renderer>().sharedMaterial = CreateMaterial("Ground", new Color(0.35f, 0.35f, 0.35f));

        // Front (+Z) red, right (+X) green, back (-Z) blue, left (-X) yellow
        CreateCube("Cube Front Red", new Vector3(0f, 1.5f, 3f), Color.red);
        CreateCube("Cube Right Green", new Vector3(3f, 1.5f, 0f), Color.green);
        CreateCube("Cube Back Blue", new Vector3(0f, 1.5f, -3f), Color.blue);
        CreateCube("Cube Left Yellow", new Vector3(-3f, 1.5f, 0f), Color.yellow);
    }

    static void CreateCube(string name, Vector3 position, Color color)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.position = position;
        cube.GetComponent<Renderer>().sharedMaterial = CreateMaterial(name, color);
    }

    static Material CreateMaterial(string name, Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        material.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(material, k_MaterialFolder + "/" + name + ".mat");
        return material;
    }
}
#endif
