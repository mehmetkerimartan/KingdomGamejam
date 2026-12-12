using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Shadowbound
{
    /// <summary>Kameraya dönük 2D karakter, can göstergesi ve niyet işareti.</summary>
    public class UnitView : MonoBehaviour
    {
        const float Scale = 0.8f;
        const float PipSize = 0.13f;
        const float SwordScale = 0.5f;
        // Kılıcın kabzası, gövdenin baktığı yandaki el hizasında.
        static readonly Vector3 SwordRest = new Vector3(.4f, .5f, -.02f);
        const float SwordTilt = -14f;

        Sprite idle, attack, hurt;
        Transform body;
        // Nefes alan ve yöne göre aynalanan katman: çizim ve kılıç bunun içinde.
        Transform pose;
        SpriteRenderer sprite;
        Transform sword;
        float facing = 1f;
        float swing;
        float breathPhase;
        TextMesh intentText;
        TextMesh hpText;
        SpriteRenderer bar;
        readonly List<SpriteRenderer> pips = new List<SpriteRenderer>();
        int maxHp;
        float barWidth;

        public Unit Unit { get; private set; }
        /// <summary>Gösterilen can; iyileşme miktarını hesaplamak için.</summary>
        public int Hp { get; private set; }
        public Vector3 Chest => transform.position + Vector3.up * 0.55f;

        public static UnitView Create(Unit unit, Transform parent, Font font)
        {
            var view = new GameObject(unit.Def.displayName).AddComponent<UnitView>();
            view.transform.SetParent(parent, false);
            view.transform.position = ViewUtil.World(unit.Pos);
            view.Build(unit, font);
            return view;
        }

        void Build(Unit unit, Font font)
        {
            Unit = unit;
            idle = ViewUtil.Pose(unit.Kind, "idle");
            attack = ViewUtil.Pose(unit.Kind, "attack");
            hurt = ViewUtil.Pose(unit.Kind, "hurt");
            maxHp = unit.MaxHp;

            SpriteRenderer contact = ViewUtil.NewSprite("Zemin", transform, ViewUtil.Disc, new Color(0, 0, 0, .35f), -4);
            contact.transform.localRotation = Quaternion.Euler(90, 0, 0);
            contact.transform.localPosition = Vector3.up * .012f;
            contact.transform.localScale = Vector3.one * .7f;

            body = new GameObject("Gövde").transform;
            body.SetParent(transform, false);
            body.localRotation = Quaternion.Euler(0, ViewUtil.CameraYaw, 0);
            pose = new GameObject("Duruş").transform;
            pose.SetParent(body, false);
            breathPhase = Random.Range(0f, Mathf.PI * 2f);

            // Dikey düzlem eğik kamerada kısalır; boyu geri kazandırıyoruz.
            float stretch = 1f / Mathf.Cos(ViewUtil.CameraPitch * Mathf.Deg2Rad);
            sprite = ViewUtil.NewSprite("Çizim", pose, idle, Color.white, 0);
            sprite.spriteSortPoint = SpriteSortPoint.Pivot;
            sprite.transform.localScale = new Vector3(Scale, Scale * stretch, Scale);
            facing = unit.Kind == UnitKind.Knight ? -1f : 1f;

            Sprite blade = ViewUtil.Pose(unit.Kind, "sword");
            if (blade != null)
            {
                SpriteRenderer s = ViewUtil.NewSprite("Kılıç", pose, blade, Color.white, 1);
                s.spriteSortPoint = SpriteSortPoint.Pivot;
                sword = s.transform;
                sword.localScale = new Vector3(SwordScale, SwordScale * stretch, SwordScale);
            }
            Update();

            float top = (unit.Kind == UnitKind.Skeleton || unit.Kind == UnitKind.Goblin ? 1.3f : 1.78f) * Scale * stretch;
            BuildHealth(top, font);
            intentText = NewText("Niyet", font, new Vector3(0, top + .34f, 0), .085f, Color.white);
            SetHp(unit.Hp);
        }

        void BuildHealth(float top, Font font)
        {
            if (maxHp <= 6)
            {
                for (int i = 0; i < maxHp; i++)
                {
                    float x = (i - (maxHp - 1) / 2f) * PipSize * 1.35f;
                    NewBar(x, top, PipSize + .05f, Color.black, 20);
                    pips.Add(NewBar(x, top, PipSize, Color.white, 21));
                }
                return;
            }
            barWidth = Unit.Kind == UnitKind.Knight ? .9f : 1.2f;
            NewBar(0, top, 1, Color.black, 20).transform.localScale = new Vector3(barWidth + .06f, .2f, 1);
            bar = NewBar(0, top, 1, Color.white, 21);
            hpText = NewText("Can", font, new Vector3(0, top, 0), .042f, Color.white);
        }

        SpriteRenderer NewBar(float x, float y, float size, Color color, int order)
        {
            SpriteRenderer r = ViewUtil.NewSprite("Can", body, ViewUtil.Square, color, order);
            r.transform.localPosition = new Vector3(x, y, 0);
            r.transform.localScale = Vector3.one * size;
            return r;
        }

        TextMesh NewText(string label, Font font, Vector3 pos, float size, Color color)
        {
            var text = new GameObject(label).AddComponent<TextMesh>();
            text.transform.SetParent(body, false);
            text.transform.localPosition = pos;
            text.font = font;
            text.fontSize = 60;
            text.characterSize = size;
            text.fontStyle = FontStyle.Bold;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = color;
            var r = text.GetComponent<MeshRenderer>();
            r.sharedMaterial = font.material;
            r.sortingOrder = 22;
            return text;
        }

        public void SetHp(int hp)
        {
            Hp = hp;
            Color full = Unit.Kind == UnitKind.Knight ? new Color(.45f, .85f, 1f) : new Color(.95f, .3f, .25f);
            for (int i = 0; i < pips.Count; i++) pips[i].color = i < hp ? full : new Color(.2f, .18f, .2f);
            if (bar == null) return;
            float ratio = (float)hp / maxHp;
            bar.color = full;
            bar.transform.localScale = new Vector3(barWidth * ratio, .14f, 1);
            bar.transform.localPosition = new Vector3(-barWidth * (1 - ratio) / 2f, bar.transform.localPosition.y, 0);
            hpText.text = hp.ToString();
        }

        public void ShowIntent(IntentType? type)
        {
            (intentText.text, intentText.color) = type switch
            {
                IntentType.Attack or IntentType.Leap => ("!", ViewUtil.Danger),
                IntentType.Heal => ("+", ViewUtil.HealGreen),
                IntentType.Summon => ("*", ViewUtil.Violet),
                IntentType.Wait => ("z", new Color(.75f, .75f, .8f)),
                _ => ("", Color.white)
            };
        }

        public IEnumerator Hop(Vector2Int to, float height, float duration)
        {
            Vector3 a = transform.position, b = ViewUtil.World(to);
            FaceTowards(b - a);
            yield return ViewUtil.Tween(duration, t =>
                transform.position = Vector3.Lerp(a, b, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * height));
        }

        /// <summary>Verilen noktalardan adım adım geçer.</summary>
        public IEnumerator Walk(IEnumerable<Vector3> path, float stepTime)
        {
            foreach (Vector3 b in path)
            {
                Vector3 a = transform.position;
                FaceTowards(b - a);
                yield return ViewUtil.Tween(stepTime, t =>
                    transform.position = Vector3.Lerp(a, b, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .12f));
            }
        }

        /// <summary>Oda başında yerdeki karanlıktan doğrulur; Melt'in tersi.</summary>
        public IEnumerator Rise(float delay)
        {
            body.localScale = new Vector3(1.3f, 0, 1);
            yield return new WaitForSeconds(delay);
            yield return ViewUtil.Tween(.35f, t =>
            {
                float k = ViewUtil.EaseOut(t);
                sprite.color = Color.Lerp(new Color(.08f, .03f, .14f), Color.white, t);
                body.localScale = new Vector3(1.3f - k * .3f, k, 1);
            });
        }

        public IEnumerator Lunge(Vector3 target)
        {
            Vector3 a = transform.position;
            Vector3 dir = (target - a).normalized * .4f;
            FaceTowards(dir);
            if (attack != null) sprite.sprite = attack;
            if (sword != null)
            {
                // Önce geriye kalkar, sonra hedefe doğru savrulur.
                yield return ViewUtil.Tween(.09f, t => swing = ViewUtil.EaseOut(t));
                yield return ViewUtil.Tween(.2f, t =>
                {
                    swing = 1f - t * 3.4f;
                    transform.position = a + dir * Mathf.Sin(t * Mathf.PI);
                });
                yield return ViewUtil.Tween(.16f, t => swing = -2.4f * (1f - ViewUtil.EaseOut(t)));
            }
            else yield return ViewUtil.Tween(.2f, t => transform.position = a + dir * Mathf.Sin(t * Mathf.PI));
            swing = 0;
            sprite.sprite = idle;
        }

        void Update()
        {
            float t = Time.time * 2.1f + breathPhase;
            float breath = Mathf.Sin(t) * .016f;
            pose.localScale = new Vector3(facing * (1f - breath * .6f), 1f + breath, 1f);
            if (sword == null) return;
            // Beklerken hafifçe süzülüp salınır; vuruşta swing kılıcı yay boyunca döndürür.
            float sway = Mathf.Sin(t * .8f) * 5f;
            sword.localPosition = SwordRest + new Vector3(-swing * .08f, Mathf.Sin(t * .8f + 1f) * .03f - Mathf.Abs(swing) * .04f, 0);
            sword.localRotation = Quaternion.Euler(0, 0, SwordTilt + sway + swing * 45f);
        }

        public IEnumerator Flinch()
        {
            if (hurt != null) sprite.sprite = hurt;
            yield return ViewUtil.Tween(.22f, t =>
            {
                sprite.color = Color.Lerp(new Color(1f, .25f, .25f), Color.white, t);
                body.localPosition = body.right * (Mathf.Sin(t * 28f) * .07f * (1 - t));
            });
            sprite.sprite = idle;
        }

        /// <summary>Ölen karakter kararıp yere, kendi gölgesine erir.</summary>
        public IEnumerator Melt()
        {
            intentText.text = "";
            foreach (Transform child in body)
                if (child != pose) child.gameObject.SetActive(false);
            if (sword != null) sword.gameObject.SetActive(false);
            Vector3 size = sprite.transform.localScale;
            yield return ViewUtil.Tween(.35f, t =>
            {
                sprite.color = Color.Lerp(Color.white, new Color(.08f, .03f, .14f), t * 2f);
                sprite.transform.localScale = new Vector3(size.x * (1 + t * .3f), size.y * (1 - t), 1);
            });
            Destroy(gameObject);
        }

        void FaceTowards(Vector3 dir)
        {
            float right = Vector3.Dot(dir, body.right);
            if (Mathf.Abs(right) > .05f) facing = right < 0 ? -1f : 1f;
        }
    }
}
