using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Management;

// Minimal XR start/stop for the XR test scene (same flow as RotorBlur's XRToggle). Press X to toggle XR.
public class XRTestToggle : MonoBehaviour
{
    bool m_Busy;

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.xKey.wasPressedThisFrame && !m_Busy)
            StartCoroutine(Toggle());
    }

    void OnDestroy()
    {
        XRManagerSettings manager = GetManager();
        if (manager != null && manager.isInitializationComplete)
        {
            manager.StopSubsystems();
            manager.DeinitializeLoader();
        }
    }

    static XRManagerSettings GetManager()
    {
        XRGeneralSettings general = XRGeneralSettings.Instance;
        return general != null ? general.Manager : null;
    }

    IEnumerator Toggle()
    {
        m_Busy = true;
        XRManagerSettings manager = GetManager();
        if (manager == null)
        {
            Debug.LogError("[XRTest] XRGeneralSettings manager not found");
        }
        else if (manager.isInitializationComplete)
        {
            manager.StopSubsystems();
            manager.DeinitializeLoader();
            Debug.Log("[XRTest] XR stopped");
        }
        else
        {
            yield return manager.InitializeLoader();
            if (manager.activeLoader == null)
            {
                Debug.LogError("[XRTest] XR initialization failed");
            }
            else
            {
                manager.StartSubsystems();
                Debug.Log("[XRTest] XR started");
            }
        }
        m_Busy = false;
    }
}
