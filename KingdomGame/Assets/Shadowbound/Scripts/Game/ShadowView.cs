using System.Collections;
using UnityEngine;

namespace Shadowbound
{
    /// <summary>Oyuncu: şövalye çiziminin yere yatırılmış siyah silueti ve parlayan gözleri.</summary>
    public class ShadowView : MonoBehaviour
    {
        Transform body;
        SpriteRenderer ring;
        SpriteRenderer[] eyes;
        float nextBlink;

        public static ShadowView Create(Sprite knight, Transform parent)
        {
            var view = new GameObject("Gölge (oyuncu)").AddComponent<ShadowView>();
            view.transform.SetParent(parent, false);
            view.Build(knight);
            return view;
        }

        void Build(Sprite knight)
        {
            ring = ViewUtil.NewSprite("Halka", transform, ViewUtil.Disc, ViewUtil.Violet.WithAlpha(.55f), -3);
            ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
            ring.transform.localPosition = Vector3.up * .02f;

            body = new GameObject("Siluet").transform;
            body.SetParent(transform, false);
            // Yere yatık; ekranda yukarı doğru uzansın diye kameranın baktığı yöne çevrili.
            body.localRotation = Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0, ViewUtil.CameraYaw, 0) * Vector3.forward);
            body.localPosition = Quaternion.Euler(0, ViewUtil.CameraYaw, 0) * Vector3.back * .42f + Vector3.up * .03f;

            SpriteRenderer silhouette = ViewUtil.NewSprite("Çizim", body, knight, new Color(.05f, .02f, .1f, 1f), -2);
            silhouette.transform.localScale = new Vector3(.62f, .72f, 1);
            eyes = new SpriteRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                eyes[i] = ViewUtil.NewSprite("Göz", body, ViewUtil.Disc, new Color(.9f, .8f, 1f), -1);
                eyes[i].transform.localPosition = new Vector3(i == 0 ? -.07f : .07f, .83f, -.01f);
                eyes[i].transform.localScale = new Vector3(.085f, .15f, 1);
            }
        }

        void Update()
        {
            float pulse = Mathf.Sin(Time.time * 3f);
            ring.transform.localScale = Vector3.one * (.92f + pulse * .04f);
            if (Time.time > nextBlink + .12f) nextBlink = Time.time + Random.Range(1.5f, 4f);
            bool closed = Time.time > nextBlink;
            foreach (SpriteRenderer eye in eyes) eye.enabled = !closed;
        }

        /// <summary>Hedefi belli bir mesafeden izler; hedef yok olunca durur.</summary>
        public IEnumerator Trail(Transform target, float distance)
        {
            while (target != null)
            {
                Vector3 to = Vector3.ProjectOnPlane(target.position, Vector3.up) - transform.position;
                float move = to.magnitude - distance;
                if (move > 0) transform.position += to.normalized * Mathf.Min(move, Time.deltaTime * 12f);
                yield return null;
            }
        }

        public IEnumerator Slide(Vector2Int to, float duration)
        {
            Vector3 a = transform.position, b = ViewUtil.World(to);
            yield return ViewUtil.Tween(duration, t => transform.position = Vector3.Lerp(a, b, ViewUtil.EaseOut(t)));
        }
    }
}
