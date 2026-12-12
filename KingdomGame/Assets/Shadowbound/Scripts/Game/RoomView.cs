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

        [Header("Işık")]
        [Tooltip("Meşale, mangal ve ateş ışıklarının gücü. Düşük tutulur: ışık havuzları gerçekçi değil, düz ve okunaklı dursun.")]
        [Range(0, 1)] public float lampScale = .4f;
        [Tooltip("Ortam ışığının çarpanı; meşaleler sönük olduğu için oda bununla aydınlanır. Karakterler etkilenmez.")]
        public float ambientBoost = 1.6f;

        [Header("Kadraj")]
        public float zoom = 5.3f;
        public Vector3 focus;

        [Header("Çıkış")]
        [SerializeField] Transform gate;
        [SerializeField] float gateRise = 2.2f;

        static readonly int RoomAmbient = Shader.PropertyToID("_RoomAmbient");

        // Paketin ateş ışıklarının bir kısmı titreşim animasyonuyla gücünü her kare yeniden yazar;
        // o yüzden güç yerine rengi kısarız. Gölge de kapanır: yumuşak gölgeli ışık havuzu fazla gerçekçi.
        void Awake()
        {
            foreach (Light lamp in GetComponentsInChildren<Light>(true))
            {
                if (lamp.type == LightType.Directional) continue;
                lamp.color *= lampScale;
                lamp.shadows = LightShadows.None;
            }
        }

        public void ApplyMood(Camera view, Light sun, RoomView next = null, float t = 0)
        {
            RoomView to = next != null ? next : this;
            view.backgroundColor = RenderSettings.fogColor = Color.Lerp(background, to.background, t);
            view.orthographicSize = Mathf.Lerp(zoom, to.zoom, t);
            Color air = Color.Lerp(ambient, to.ambient, t);
            RenderSettings.ambientLight = air * Mathf.Lerp(ambientBoost, to.ambientBoost, t);
            // Karakter shader'ı bununla odanın havasını alır; çarpansız renk, karakterler solmasın.
            Shader.SetGlobalColor(RoomAmbient, air);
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
