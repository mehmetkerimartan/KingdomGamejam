using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shadowbound
{
    public class UnitView : MonoBehaviour
    {
        const float Scale = 1f;
        // Boss çizimi öteki karakterlerden iri durur: geniş boss odasında gözden kaçmasın.
        float size = 1f;
        const float PipSize = 0.13f;

        // Elde tutulan silah: kabzası çizimdeki yumruğa oturur, yumruk kabzanın üstüne ayrıca çizilir ki
        // silah kavranmış görünsün. Hand çizimde yumruğun ortası (üstten), Fist yumruğun kutusu (alttan sayılır).
        readonly struct Grip
        {
            public readonly string Pose;
            public readonly Vector2 Hand;
            public readonly Rect Fist;
            public readonly float Size, Tilt;

            public Grip(string pose, Vector2 hand, Rect fist, float size, float tilt)
            {
                Pose = pose;
                Hand = hand;
                Fist = fist;
                Size = size;
                Tilt = tilt;
            }
        }

        static Grip? GripOf(UnitKind kind) => kind switch
        {
            UnitKind.Knight => new Grip("sword", new Vector2(641, 560), new Rect(612, 439, 52, 50), .8f, -10f),
            UnitKind.Ogre => new Grip("club", new Vector2(849, 568), new Rect(778, 410, 142, 92), .86f, -8f),
            UnitKind.Wizard => new Grip("staff", new Vector2(683, 625), new Rect(652, 361, 63, 81), .92f, -4f),
            _ => null
        };
        // Düşman gölgeleri oyuncununki gibi yuvarlak ve koyu, ama soluk kırmızıya çalar.
        static readonly Color CastColor = new Color(.2f, .03f, .04f, .92f);
        // Şövalyenin altındaki gölge kırmızıya çalmaz; oyuncunun gölgesi bunun üstünden uzanır.
        static readonly Color KnightCast = new Color(0f, 0f, .01f, .8f);
        Color castColor;

        Sprite idle, attack, hurt;
        Transform body;
        // Nefes alan ve yöne göre aynalanan katman: çizim ve kılıç bunun içinde.
        Transform pose;
        SpriteRenderer sprite;
        // Yere düşen gölge; şövalyede yok, çünkü onun gölgesi oyuncunun kendisi.
        SpriteRenderer cast;
        Transform sword;
        Vector3 swordRest;
        float swordTilt;
        bool heavy;
        bool big;
        SpriteRenderer fist;
        Transform rock;
        Vector3 rockRest;
        static Material outline;
        // Varsayılan sprite materyali saydamlığı ayrı bir dokudan okuyor; yer lekeleri bununla çizilir.
        static Material flat;
        // Gövdenin ve yumruğun malzemesi: ışığı alır, ayaklara doğru kararır. Yumruğunkinde kontur yok.
        static Material bodyMat, fistMat;
        bool dying;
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
        // İyileşmede kaç can geldiği bundan hesaplanır.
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
            Sprite[] looks = ViewUtil.Looks(unit.Kind);
            int look = Random.Range(0, Mathf.Max(1, looks.Length));
            idle = looks.Length > 0 ? looks[look] : null;
            attack = ViewUtil.Pose(unit.Kind, "attack");
            hurt = ViewUtil.Pose(unit.Kind, "hurt");
            maxHp = unit.MaxHp;

            SpriteRenderer contact = ViewUtil.NewSprite("Zemin", transform, ViewUtil.SoftDisc, new Color(0, 0, 0, .6f), -4);
            contact.transform.localRotation = Quaternion.Euler(90, 0, 0);
            contact.transform.localPosition = Vector3.up * .012f;
            contact.transform.localScale = new Vector3(.62f, .5f, 1);

            body = new GameObject("Gövde").transform;
            body.SetParent(transform, false);
            body.localRotation = Quaternion.Euler(0, ViewUtil.ViewYaw, 0);
            pose = new GameObject("Duruş").transform;
            pose.SetParent(body, false);
            breathPhase = Random.Range(0f, Mathf.PI * 2f);

            // Dikey düzlem eğik kamerada kısalır; boyu geri kazandırıyoruz.
            float stretch = 1f / Mathf.Cos(ViewUtil.CameraPitch * Mathf.Deg2Rad);
            if (outline == null) outline = Resources.Load<Material>("Materials/CharacterOutline");
            // Çizim, kılıç ve yumruk tek parça sıralansın; yoksa kılıç öndeki karakterin üstüne taşar.
            pose.gameObject.AddComponent<SortingGroup>();
            sprite = ViewUtil.NewSprite("Çizim", pose, idle, Color.white, 0);
            sprite.spriteSortPoint = SpriteSortPoint.Pivot;
            if (outline != null)
            {
                // Gövde ayaklarına doğru kararır; silahlar kararmaz, onlar ortak malzemede kalır.
                if (bodyMat == null) { bodyMat = new Material(outline) { name = "CharacterBody" }; bodyMat.SetFloat("_FootShade", 1f); }
                sprite.sharedMaterial = bodyMat;
            }
            if (flat == null) flat = new Material(contact.sharedMaterial.shader);
            contact.sharedMaterial = flat;
            big = unit.Kind is UnitKind.Ogre or UnitKind.Centaur or UnitKind.Vizier;
            size = unit.Kind == UnitKind.Centaur ? 1.9f : 1f;
            {
                bool knight = unit.Kind == UnitKind.Knight;
                castColor = knight ? KnightCast : CastColor;
                cast = ViewUtil.NewSprite("Gölgesi", transform, ViewUtil.SoftDisc, castColor, knight ? -6 : -4);
                cast.sharedMaterial = flat;
            }
            sprite.transform.localScale = new Vector3(Scale, Scale * stretch, Scale);
            facing = unit.Kind == UnitKind.Knight ? -1f : 1f;

            Grip? grip = GripOf(unit.Kind);
            // Renk çeşidinin kendi silahı varsa onu tutar: wizard_idle2 ile wizard_staff2 gibi.
            Sprite blade = grip == null ? null
                : (look > 0 ? ViewUtil.Pose(unit.Kind, grip.Value.Pose + (look + 1)) : null) ?? ViewUtil.Pose(unit.Kind, grip.Value.Pose);
            if (blade != null)
            {
                Grip g = grip.Value;
                SpriteRenderer s = ViewUtil.NewSprite("Silah", pose, blade, Color.white, 1);
                s.spriteSortPoint = SpriteSortPoint.Pivot;
                if (outline != null) s.sharedMaterial = outline;
                sword = s.transform;
                sword.localScale = new Vector3(g.Size, g.Size * stretch, g.Size);
                swordRest = new Vector3((g.Hand.x - 512) / 512f * Scale, (896 - g.Hand.y) / 512f * Scale * stretch, -.02f);
                swordTilt = g.Tilt;
                heavy = unit.Kind == UnitKind.Ogre;
                if (idle != null)
                {
                    Rect box = g.Fist;
                    Vector2 pivot = new Vector2((idle.pivot.x - box.x) / box.width, (idle.pivot.y - box.y) / box.height);
                    Sprite hand = Sprite.Create(idle.texture, box, pivot, idle.pixelsPerUnit);
                    fist = ViewUtil.NewSprite("Yumruk", pose, hand, Color.white, 2);
                    if (bodyMat != null)
                    {
                        if (fistMat == null) { fistMat = new Material(bodyMat) { name = "CharacterFist" }; fistMat.SetColor("_OutlineColor", Color.clear); }
                        fist.sharedMaterial = fistMat;
                    }
                    fist.transform.localScale = sprite.transform.localScale;
                }
            }
            Sprite stone = ViewUtil.Pose(unit.Kind, "rock");
            if (stone != null)
            {
                SpriteRenderer s = ViewUtil.NewSprite("Taş", pose, stone, Color.white, 1);
                s.spriteSortPoint = SpriteSortPoint.Pivot;
                if (outline != null) s.sharedMaterial = outline;
                rock = s.transform;
                rock.localScale = sprite.transform.localScale;
                // Taş çizimde kalkık yumruğun üstünde: (363, 342) pikseli, çizimin pivotu (512, 896).
                rockRest = new Vector3((363 - 512) / 512f * Scale, (896 - 342.5f) / 512f * Scale * stretch, -.01f);
                rock.localPosition = rockRest;
            }
            Update();

            float top = (unit.Kind == UnitKind.Skeleton || unit.Kind == UnitKind.Goblin ? 1.3f : unit.Kind == UnitKind.Centaur ? 1.95f : 1.78f) * Scale * stretch * size;
            // Şövalyenin canı arayüzde görünür; başının üstünde yazmaz.
            if (unit.Kind != UnitKind.Knight) BuildHealth(top, font);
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

        // throwRock: goblin taşı uzaktan fırlatır; yoksa taşı elinde tutup yakından vurur.
        public IEnumerator Lunge(Vector3 target, bool throwRock = false)
        {
            Vector3 a = transform.position;
            Vector3 dir = (target - a).normalized * .4f;
            FaceTowards(dir);
            if (attack != null) sprite.sprite = attack;
            if (rock != null && throwRock) yield return Throw(target + Vector3.up * .55f);
            else if (rock != null) yield return Bash(a, dir);
            else if (sword != null && heavy)
            {
                // Sopa ağır: yavaşça geriye kalkar, bir an bekler, önüne zınk diye iner ve yerde kalır.
                yield return ViewUtil.Tween(.28f, t => swing = 1.5f * ViewUtil.EaseOut(t));
                yield return new WaitForSeconds(.08f);
                yield return ViewUtil.Tween(.1f, t =>
                {
                    swing = 1.5f - t * t * 3.6f;
                    transform.position = a + dir * .6f * t;
                });
                yield return new WaitForSeconds(.12f);
                yield return ViewUtil.Tween(.25f, t =>
                {
                    swing = -2.1f * (1f - ViewUtil.EaseOut(t));
                    transform.position = a + dir * .6f * (1f - t);
                });
            }
            else if (sword != null)
            {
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

        // Taşı yay çizerek hedefe atar; taş kısa süre sonra yumrukta yeniden belirir.
        IEnumerator Throw(Vector3 target)
        {
            Vector3 back = Vector3.left * .06f;
            yield return ViewUtil.Tween(.12f, t => rock.localPosition = rockRest + back * t * 3f + Vector3.up * .08f * t);
            Vector3 from = rock.position;
            float spin = facing * -720f;
            yield return ViewUtil.Tween(.26f, t =>
            {
                rock.position = Vector3.Lerp(from, target, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .7f);
                rock.localRotation = Quaternion.Euler(0, 0, spin * t);
            });
            rock.gameObject.SetActive(false);
            StartCoroutine(Regrab());
        }

        // Taşı başının üstüne kaldırır, öne atılıp hedefin üstüne indirir.
        IEnumerator Bash(Vector3 a, Vector3 dir)
        {
            Vector3 raised = rockRest + new Vector3(-.08f, .16f, 0);
            Vector3 struck = rockRest + new Vector3(.18f, -.12f, 0);
            yield return ViewUtil.Tween(.14f, t => rock.localPosition = Vector3.Lerp(rockRest, raised, ViewUtil.EaseOut(t)));
            yield return new WaitForSeconds(.05f);
            yield return ViewUtil.Tween(.1f, t =>
            {
                rock.localPosition = Vector3.Lerp(raised, struck, t * t);
                transform.position = a + dir * t;
            });
            yield return ViewUtil.Tween(.2f, t =>
            {
                rock.localPosition = Vector3.Lerp(struck, rockRest, ViewUtil.EaseOut(t));
                transform.position = a + dir * (1f - t);
            });
        }

        IEnumerator Regrab()
        {
            yield return new WaitForSeconds(.35f);
            if (dying) yield break;
            rock.localPosition = rockRest;
            rock.localRotation = Quaternion.identity;
            rock.gameObject.SetActive(true);
            Vector3 size = sprite.transform.localScale;
            yield return ViewUtil.Tween(.15f, t => rock.localScale = size * ViewUtil.EaseOut(t));
        }

        void LateUpdate()
        {
            if (fist != null) fist.color = sprite.color;
            if (cast == null) return;
            // Işık tepeden geliyormuş gibi tam ayağın altında yuvarlak bir leke; iri düşmanlarınki daha geniş.
            Vector3 feet = transform.position;
            // Zıplarken küçülür; doğarken ve erirken çizimle birlikte büyüyüp söner.
            float lift = Mathf.Clamp01(1f - feet.y * 2.5f);
            float grow = Mathf.Clamp01(body.localScale.y) * Mathf.Clamp01(sprite.transform.localScale.y / (Scale / Mathf.Cos(ViewUtil.CameraPitch * Mathf.Deg2Rad)));
            // Yumuşak lekenin kenarı söndüğü için bir tık geniş: görünen koyu kısım eskisi kadar kalır.
            float spread = Mathf.Max((big ? 1.35f : .95f) * size * grow * lift, .01f);
            cast.transform.SetPositionAndRotation(new Vector3(feet.x, .03f, feet.z), Quaternion.Euler(90, 0, 0));
            cast.transform.localScale = new Vector3(spread, spread, 1);
            cast.color = castColor.WithAlpha(castColor.a * Mathf.Min(1f, sprite.color.a));
        }

        void Update()
        {
            body.localRotation = Quaternion.Euler(0, ViewUtil.ViewYaw, 0);
            float t = Time.time * 2.1f + breathPhase;
            float breath = Mathf.Sin(t) * .016f;
            pose.localScale = new Vector3(facing * (1f - breath * .6f), 1f + breath, 1f) * size;
            if (sword == null) return;
            // swing: 1 geriye kalkmış, negatif öne savrulmuş. Kabza yumrukta kalır, yalnızca kılıç döner.
            float sway = Mathf.Sin(t * .8f) * 4f;
            sword.localPosition = swordRest;
            sword.localRotation = Quaternion.Euler(0, 0, swordTilt + sway + swing * 45f);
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

        public IEnumerator Melt()
        {
            dying = true;
            intentText.text = "";
            foreach (Transform child in body)
                if (child != pose) child.gameObject.SetActive(false);
            if (sword != null) sword.gameObject.SetActive(false);
            if (rock != null) rock.gameObject.SetActive(false);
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
