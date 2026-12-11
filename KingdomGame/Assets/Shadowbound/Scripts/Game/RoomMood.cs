using UnityEngine;

namespace Shadowbound
{
    /// <summary>Oda prefab'ının kökünde durur; oda açılınca arka plan ve ortam ışığını ayarlar.</summary>
    public class RoomMood : MonoBehaviour
    {
        [SerializeField] Color background = Color.black;
        [SerializeField] Color ambient = Color.gray;

        void OnEnable()
        {
            Camera.main.backgroundColor = background;
            RenderSettings.ambientLight = ambient;
        }
    }
}
