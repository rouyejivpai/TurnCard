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
        private const string CardAlphaMaterialPath = "UI/Fx/CardDrainAlpha";
        private const string BeamMaterialPath = "UI/Fx/DrainBeam";

        /// <summary>卡牌特效挂点：比卡面外扩一圈，特效画在这里就不会被卡面矩形裁出硬边。</summary>
        private const string AnchorName = "FxAnchor";
        private static float FxPadding => DrainFxSettings.Current.Padding;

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
                    s_MarkMaterial.SetFloat("_Intensity", DrainFxSettings.Current.MarkIntensity);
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

        private static Material LoadCardAlphaMaterial()
        {
            if (s_CardAlphaMaterial == null)
            {
                s_CardAlphaMaterial = Resources.Load<Material>(CardAlphaMaterialPath);
            }

            return s_CardAlphaMaterial;
        }

        private static Material s_CardAlphaMaterial;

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

            DrainFxSettings cfg = DrainFxSettings.Current;
            Vector4 cardEdge = CardEdgeFor(caster.Rect);

            // 后层：Alpha 混合的暗红烟，负责压暗卡面、给出体积
            Material alphaBase = LoadCardAlphaMaterial();
            var backMaterial = new Material(alphaBase != null ? alphaBase : cardBase) { name = "CardSmokeBack" };
            backMaterial.SetTexture("_NoiseTex", DrainFxNoise.Texture);
            backMaterial.SetVector("_CardEdge", cardEdge);
            backMaterial.SetColor("_ColorA", new Color(0.32f, 0.01f, 0.04f, 1f));
            backMaterial.SetColor("_ColorB", new Color(0.55f, 0.04f, 0.06f, 1f));
            backMaterial.SetFloat("_Progress", 0f);
            backMaterial.SetFloat("_Phase", 0f);
            backMaterial.SetFloat("_NoiseScale", 0.9f);
            backMaterial.SetFloat("_FlowSpeed", 0.13f);
            backMaterial.SetFloat("_Intensity", cfg.MistIntensity * 0.55f);

            // 前层：加法混合的亮红丝，负责发光细节
            var frontMaterial = new Material(cardBase) { name = "CardSmokeFront" };
            frontMaterial.SetTexture("_NoiseTex", DrainFxNoise.Texture);
            frontMaterial.SetVector("_CardEdge", cardEdge);
            frontMaterial.SetFloat("_Progress", 0f);
            frontMaterial.SetFloat("_Phase", 3.7f);
            frontMaterial.SetFloat("_NoiseScale", 1.9f);
            frontMaterial.SetFloat("_FlowSpeed", 0.3f);
            frontMaterial.SetFloat("_Intensity", cfg.MistIntensity * 0.75f);

            var beamMaterial = new Material(beamBase) { name = "DrainBeam(Runtime)" };
            beamMaterial.SetTexture("_NoiseTex", DrainFxNoise.Texture);
            beamMaterial.SetFloat("_Progress", 0f);
            beamMaterial.SetFloat("_Intensity", cfg.BeamIntensity);

            // 卡面雾：挂在卡牌的特效挂点上（外扩一圈），不会被卡面矩形裁出硬边
            RectTransform anchor = GetFxAnchor(caster.Rect);
            RawImage mistBack = CreateQuad(anchor, "MistBack", backMaterial);
            FillAnchor(mistBack.rectTransform);
            RawImage mistFront = CreateQuad(anchor, "MistFront", frontMaterial);
            FillAnchor(mistFront.rectTransform);

            // 光束：从玩家血条指向敌卡
            RawImage beam = CreateQuad(hostRect, "Beam", beamMaterial);
            PlaceBeam(beam.rectTransform, hostRect, canvas, playerHpBar, caster.Rect, cfg.BeamWidth);

            Sequence seq = DOTween.Sequence();

            // 雾：扫过 + 亮度衰减（两层一起）
            seq.Join(DOTween.To(() => backMaterial.GetFloat("_Progress"),
                v => backMaterial.SetFloat("_Progress", v), 1.15f, cfg.MistSweep).SetEase(Ease.OutQuad));
            seq.Join(DOTween.To(() => frontMaterial.GetFloat("_Progress"),
                v => frontMaterial.SetFloat("_Progress", v), 1.15f, cfg.MistSweep * 0.85f).SetEase(Ease.OutQuad));
            seq.Insert(cfg.MistSweep * 0.27f, DOTween.To(() => backMaterial.GetFloat("_Intensity"),
                v => backMaterial.SetFloat("_Intensity", v), 0f, cfg.MistFade));
            seq.Insert(cfg.MistSweep * 0.2f, DOTween.To(() => frontMaterial.GetFloat("_Intensity"),
                v => frontMaterial.SetFloat("_Intensity", v), 0f, cfg.MistFade * 0.9f));

            // 光束：生长 → 亮度衰减
            seq.Join(DOTween.To(() => beamMaterial.GetFloat("_Progress"),
                v => beamMaterial.SetFloat("_Progress", v), 1f, cfg.BeamGrow).SetEase(Ease.OutCubic));
            seq.Insert(cfg.BeamGrow + 0.06f, DOTween.To(() => beamMaterial.GetFloat("_Intensity"),
                v => beamMaterial.SetFloat("_Intensity", v), 0f, cfg.BeamFade));

            seq.OnComplete(() =>
            {
                if (mistBack != null)
                {
                    Object.Destroy(mistBack.gameObject);
                }

                if (mistFront != null)
                {
                    Object.Destroy(mistFront.gameObject);
                }

                if (host != null)
                {
                    Object.Destroy(host);
                }

                Object.Destroy(backMaterial);
                Object.Destroy(frontMaterial);
                Object.Destroy(beamMaterial);
            });
        }

        /// <summary>把 quad 铺满父级挂点（跟随卡面尺寸/缩放）。</summary>
        private static void FillAnchor(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localRotation = Quaternion.identity;
            rect.SetAsLastSibling();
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
            RectTransform from, RectTransform to, float width)
        {
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

            Vector2 fromLocal = ToLocal(host, cam, from.position);
            Vector2 toLocal = ToLocal(host, cam, to.position);
            Vector2 dir = toLocal - fromLocal;
            float length = dir.magnitude;

            beam.pivot = new Vector2(0.5f, 0f);
            beam.anchoredPosition = fromLocal;
            beam.sizeDelta = new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, length));
            beam.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
        }

        private static Vector2 ToLocal(RectTransform host, Camera cam, Vector3 world)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(host, screen, cam, out Vector2 local);
            return local;
        }

        /// <summary>取（或创建）卡牌的特效挂点：铺满卡面并向外扩 padding，不参与卡面裁切。</summary>
        public static RectTransform GetFxAnchor(RectTransform cardRect)
        {
            Transform existing = cardRect.Find(AnchorName);
            if (existing != null)
            {
                return (RectTransform)existing;
            }

            var go = new GameObject(AnchorName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(cardRect, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-FxPadding, -FxPadding);
            rect.offsetMax = new Vector2(FxPadding, FxPadding);
            rect.localScale = Vector3.one;
            rect.SetAsLastSibling();
            return rect;
        }

        /// <summary>把卡面尺寸换算成 shader 需要的外扩比例（卡面半径 / 挂点半径）。</summary>
        private static Vector4 CardEdgeFor(RectTransform cardRect)
        {
            Vector2 size = cardRect.rect.size;
            float ex = size.x / Mathf.Max(1f, size.x + FxPadding * 2f);
            float ey = size.y / Mathf.Max(1f, size.y + FxPadding * 2f);
            return new Vector4(ex, ey, 0f, 0f);
        }

        /// <summary>手牌常驻标记：给卡面盖一层低强度边缘雾（材质共享，靠 _Time 自行脉动）。</summary>
        public static void SetHandMark(RectTransform cardRect, bool on)
        {
            RectTransform anchor = GetFxAnchor(cardRect);
            const string markName = "DrainMark";

            Transform existing = anchor.Find(markName);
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

            RawImage mark = CreateQuad(anchor, markName, material);
            RectTransform rect = mark.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localRotation = Quaternion.identity;
            rect.SetAsLastSibling();

            // 共享材质：卡面尺寸一致，直接用当前这张卡的换算结果
            material.SetVector("_CardEdge", CardEdgeFor(cardRect));
        }
    }
}
