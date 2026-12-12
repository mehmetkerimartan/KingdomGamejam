using System.Collections;
using UnityEngine;

namespace Shadowbound
{
    public class RoomView : MonoBehaviour
    {
        [Header("Hava")]
        [Tooltip("Arka plan ve sis rengi.")] public Color background = Color.black;
        public Color ambient = Color.gray;
        public Color sunColor = Color.white;
        public float sunPower = 1.5f;
        public Vector3 sunAngles = new Vector3(50, 75, 0);
        [Tooltip("Sisin başladığı ve her şeyi kapattığı uzaklık. Kamera odanın ortasına 40 birim uzaktadır.")]
        public Vector2 fog = new Vector2(44, 70);
        [Tooltip("Tahtanın dışını karartan perdenin gücü: 0 hiç, 1 tam.")]
        [Range(0, 1)] public float outsideDark = 1f;

        [Header("Kadraj")]
        public float zoom = 5.3f;
        public Vector3 focus;

        [Header("Çıkış")]
        [SerializeField] Transform gate;
        [SerializeField] float gateRise = 2.2f;

        static readonly int RoomAmbient = Shader.PropertyToID("_RoomAmbient");

        public void ApplyMood(Camera view, Light sun, RoomView next = null, float t = 0)
        {
            RoomView to = next != null ? next : this;
            view.backgroundColor = RenderSettings.fogColor = Color.Lerp(background, to.background, t);
            view.orthographicSize = Mathf.Lerp(zoom, to.zoom, t);
            RenderSettings.ambientLight = Color.Lerp(ambient, to.ambient, t);
            // Karakter shader'ı bununla odanın havasını alır.
            Shader.SetGlobalColor(RoomAmbient, RenderSettings.ambientLight);
            RenderSettings.fogStartDistance = Mathf.Lerp(fog.x, to.fog.x, t);
            RenderSettings.fogEndDistance = Mathf.Lerp(fog.y, to.fog.y, t);
            sun.color = Color.Lerp(sunColor, to.sunColor, t);
            sun.intensity = Mathf.Lerp(sunPower, to.sunPower, t);
            sun.transform.rotation = Quaternion.Slerp(Quaternion.Euler(sunAngles), Quaternion.Euler(to.sunAngles), t);
        }

        public IEnumerator OpenGate()
        {
            if (gate == null) yield break;
            Vector3 closed = gate.localPosition;
            yield return ViewUtil.Tween(.7f, t => gate.localPosition = closed + Vector3.up * (gateRise * ViewUtil.EaseOut(t)));
        }
    }
}
