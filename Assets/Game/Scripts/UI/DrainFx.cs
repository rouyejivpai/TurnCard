using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 「代价 / 吸血」表现：敌人卡上紫雾缭绕 + 一条从玩家血条抽向该卡的光束。
    /// 全程 shader 程序化生成（噪声也是运行时生成的），不依赖美术贴图。
    /// 手牌里的「常驻标记」用同一套 shader 的边缘雾，由 <see cref="SetHandMark"/> 开关。
    /// </summary>
    public static class DrainFx
    {
        private const string CardMaterialPath = "UI/Fx/CardDrain";
        private const string BeamMaterialPath = "UI/Fx/DrainBeam";

        private static Material s_CardMaterial;
        private static Material s_BeamMaterial;
        private static Material s_MarkMaterial;
        private static bool s_MissingLogged;

        /// <summary>手牌上「再打出会触发代价」的常驻标记材质（所有标记牌共享，脉冲同步）。</summary>
        public static Material MarkMaterial
        {
            get
            {
                if (s_MarkMaterial == null)
                {
                    Material baseMaterial = LoadCardMaterial();
                    if (baseMaterial == null)
                    {
                        return null;
                    }

                    s_MarkMaterial = new Material(baseMaterial)
                    {
                        name = "CardDrainMark",
                    };
                    s_MarkMaterial.SetTexture("_NoiseTex", DrainFxNoise.Texture);
                    s_MarkMaterial.SetFloat("_EdgeOnly", 1f);
                    s_MarkMaterial.SetFloat("_Progress", -1f);
                    s_MarkMaterial.SetFloat("_Intensity", 1.0f);
                }

                return s_MarkMaterial;
            }
        }

        private static Material LoadCardMaterial()
        {
            if (s_CardMaterial == null)
            {
                s_CardMaterial = Resources.Load<Material>(CardMaterialPath);
                if (s_CardMaterial == null && !s_MissingLogged)
                {
                    s_MissingLogged = true;
                    Debug.LogWarning("[吸血特效] 缺少材质 Resources/" + CardMaterialPath + "，效果会退化为不显示");
                }
            }

            return s_CardMaterial;
        }

        private static Material LoadBeamMaterial()
        {
            if (s_BeamMaterial == null)
            {
                s_BeamMaterial = Resources.Load<Material>(BeamMaterialPath);
            }

            return s_BeamMaterial;
        }

        /// <summary>
        /// 播一次吸血：卡面紫雾扫过 + 玩家血条到敌卡的光束。
        /// 参数缺失时静默跳过，不阻塞战斗流程。
        /// </summary>
        public static void Play(EnemyCardView caster, RectTransform playerHpBar)
        {
            if (caster == null || playerHpBar == null)
            {
                return;
            }

            Canvas canvas = caster.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return;
            }

            Material cardBase = LoadCardMaterial();
            Material beamBase = LoadBeamMaterial();
            if (cardBase == null || beamBase == null)
            {
                return;
            }

            Transform root = canvas.rootCanvas != null ? canvas.rootCanvas.transform : canvas.transform;
            var host = new GameObject("DrainFx", typeof(RectTransform));
            var hostRect = (RectTransform)host.transform;
            hostRect.SetParent(root, false);
            hostRect.anchorMin = Vector2.zero;
            hostRect.anchorMax = Vector2.one;
            hostRect.offsetMin = Vector2.zero;
            hostRect.offsetMax = Vector2.zero;
            hostRect.SetAsLastSibling();

            var group = host.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var cardMaterial = new Material(cardBase) { name = "CardDrain(Runtime)" };
            // 关键：噪声贴图必须显式绑上，否则采样到全黑，雾气 alpha 恒为 0（完全不可见）
            cardMaterial.SetTexture("_NoiseTex", DrainFxNoise.Texture);
            cardMaterial.SetFloat("_Progress", 0f);
            cardMaterial.SetFloat("_Intensity", 1.15f);

            var beamMaterial = new Material(beamBase) { name = "DrainBeam(Runtime)" };
            beamMaterial.SetTexture("_NoiseTex", DrainFxNoise.Texture);
            beamMaterial.SetFloat("_Progress", 0f);
            beamMaterial.SetFloat("_Intensity", 1.25f);

            // 卡面雾：贴在敌卡上，随卡片翻转/缩放一起动
            RawImage mist = CreateQuad(hostRect, "Mist", cardMaterial);
            RectTransform mistRect = mist.rectTransform;
            mistRect.position = caster.Rect.position;
            mistRect.sizeDelta = caster.Rect.rect.size;
            mistRect.rotation = caster.Rect.rotation;
            mistRect.SetAsLastSibling();

            // 光束：从玩家血条指向敌卡
            RawImage beam = CreateQuad(hostRect, "Beam", beamMaterial);
            PlaceBeam(beam.rectTransform, hostRect, canvas, playerHpBar, caster.Rect);

            Sequence seq = DOTween.Sequence();

            // 雾：扫过 + 亮度衰减
            seq.Join(DOTween.To(() => cardMaterial.GetFloat("_Progress"),
                v => cardMaterial.SetFloat("_Progress", v), 1.15f, 0.55f).SetEase(Ease.OutQuad));
            seq.Insert(0.15f, DOTween.To(() => cardMaterial.GetFloat("_Intensity"),
                v => cardMaterial.SetFloat("_Intensity", v), 0f, 0.6f));

            // 光束：生长 → 亮度衰减
            seq.Join(DOTween.To(() => beamMaterial.GetFloat("_Progress"),
                v => beamMaterial.SetFloat("_Progress", v), 1f, 0.34f).SetEase(Ease.OutCubic));
            seq.Insert(0.4f, DOTween.To(() => beamMaterial.GetFloat("_Intensity"),
                v => beamMaterial.SetFloat("_Intensity", v), 0f, 0.45f));

            seq.OnComplete(() =>
            {
                if (host != null)
                {
                    Object.Destroy(host);
                }

                Object.Destroy(cardMaterial);
                Object.Destroy(beamMaterial);
            });
        }

        private static RawImage CreateQuad(RectTransform parent, string name, Material material)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            var image = go.GetComponent<RawImage>();
            image.texture = Texture2D.whiteTexture;
            image.material = material;
            image.raycastTarget = false;
            image.color = Color.white;
            return image;
        }

        private static void PlaceBeam(RectTransform beam, RectTransform host, Canvas canvas,
            RectTransform from, RectTransform to)
        {
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

            Vector2 fromLocal = ToLocal(host, cam, from.position);
            Vector2 toLocal = ToLocal(host, cam, to.position);
            Vector2 dir = toLocal - fromLocal;
            float length = dir.magnitude;

            beam.pivot = new Vector2(0.5f, 0f);
            beam.anchoredPosition = fromLocal;
            beam.sizeDelta = new Vector2(34f, Mathf.Max(1f, length));
            beam.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
        }

        private static Vector2 ToLocal(RectTransform host, Camera cam, Vector3 world)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(host, screen, cam, out Vector2 local);
            return local;
        }

        /// <summary>手牌常驻标记：给卡面盖一层低强度边缘雾（材质共享，靠 _Time 自行脉动）。</summary>
        public static void SetHandMark(RectTransform cardRect, bool on)
        {
            const string markName = "DrainMark";

            Transform existing = cardRect.Find(markName);
            if (!on)
            {
                if (existing != null)
                {
                    if (Application.isPlaying)
                    {
                        Object.Destroy(existing.gameObject);
                    }
                    else
                    {
                        Object.DestroyImmediate(existing.gameObject);
                    }
                }

                return;
            }

            if (existing != null)
            {
                return;
            }

            Material material = MarkMaterial;
            if (material == null)
            {
                return;
            }

            RawImage mark = CreateQuad(cardRect, markName, material);
            RectTransform rect = mark.rectTransform;
            // 铺满整张卡：手牌尺寸由布局决定，用锚点铺满比记 sizeDelta 可靠
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localRotation = Quaternion.identity;
            rect.SetAsLastSibling();
        }
    }
}
