using UnityEngine;
using UnityEngine.InputSystem;

namespace Shadowbound
{
    // Oyuncunun kamerası: fare tekerleği yakınlaştırır/uzaklaştırır, sağ tuşla sürüklemek kaydırır.
    // Kamerayı oyunun kendisi de taşır (oda geçişi, sarsıntı, dönüş); onların yazdığı konumu ve boyu
    // temel kabul eder, oyuncunun payını her kare üstüne ekler. Oda değişince pay sıfırlanır.
    public class CameraControl : MonoBehaviour
    {
        const float MinZoom = .5f;
        const float MaxZoom = 1.3f;
        const float ZoomStep = .1f;
        const float Ease = 14f;

        Camera view;
        BoardView board;
        Object room;
        float zoom = 1f, zoomGoal = 1f;
        Vector2 pan;
        Vector3 appliedPos;
        float appliedSize;
        Vector3 basePos;
        float baseSize;
        bool applied;

        public static CameraControl Attach(Camera view, BoardView board)
        {
            var control = view.gameObject.GetComponent<CameraControl>();
            if (control == null) control = view.gameObject.AddComponent<CameraControl>();
            control.view = view;
            control.board = board;
            return control;
        }

        void LateUpdate()
        {
            if (view == null) return;
            // Oyun kamerayı bizden sonra yerinden oynattıysa yeni temel odur; oynatmadıysa payımızı geri al.
            Vector3 pos = view.transform.position;
            float size = view.orthographicSize;
            basePos = applied && (pos - appliedPos).sqrMagnitude < 1e-8f ? basePos : pos;
            baseSize = applied && Mathf.Abs(size - appliedSize) < 1e-5f ? baseSize : size;

            if (board != null && board.Room != room)
            {
                room = board.Room;
                zoom = zoomGoal = 1f;
                pan = Vector2.zero;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && Application.isFocused)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > .01f)
                    zoomGoal = Mathf.Clamp(zoomGoal * (1f - Mathf.Sign(wheel) * ZoomStep), MinZoom, MaxZoom);
                if (mouse.rightButton.isPressed)
                {
                    // Ekrandaki piksel kaydırması ortografik kamerada dünya birimine çevrilir; tutulan yer imleçle gelir.
                    Vector2 delta = mouse.delta.ReadValue();
                    float perPixel = 2f * baseSize * zoom / Mathf.Max(1, Screen.height);
                    pan -= delta * perPixel;
                }
            }
            zoom = Mathf.Lerp(zoom, zoomGoal, 1f - Mathf.Exp(-Ease * Time.unscaledDeltaTime));

            // Oda dışına çok kaçmasın: kaydırma odanın görünen boyunun yarısıyla sınırlı.
            float limit = baseSize * 1.1f;
            pan = Vector2.ClampMagnitude(pan, limit);

            appliedSize = view.orthographicSize = baseSize * zoom;
            appliedPos = view.transform.position = basePos + view.transform.right * pan.x + view.transform.up * pan.y;
            applied = true;
        }
    }
}
