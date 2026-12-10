using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace RoomTest
{
    /// <summary>Mueve la cámara con la cabeza (ojo central de las gafas), sin depender de otros paquetes.</summary>
    public class HeadPose : MonoBehaviour
    {
        readonly List<InputDevice> m_Devices = new List<InputDevice>();

        void OnEnable() => Application.onBeforeRender += Apply;
        void OnDisable() => Application.onBeforeRender -= Apply;
        void Update() => Apply();

        void Apply()
        {
            InputDevices.GetDevicesAtXRNode(XRNode.CenterEye, m_Devices);
            if (m_Devices.Count == 0) InputDevices.GetDevicesAtXRNode(XRNode.Head, m_Devices);
            if (m_Devices.Count == 0) return;
            var d = m_Devices[0];
            if (d.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 p) ||
                d.TryGetFeatureValue(CommonUsages.devicePosition, out p))
                transform.localPosition = p;
            if (d.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion r) ||
                d.TryGetFeatureValue(CommonUsages.deviceRotation, out r))
                transform.localRotation = r;
        }
    }
}
