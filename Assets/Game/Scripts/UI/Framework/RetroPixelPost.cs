using System.Collections.Generic;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 复古像素感后处理（内置渲染管线）。
    ///
    /// 挂到负责渲染 UI 的那台相机上即可。开启后有两个动作：
    ///   1) 把根 Canvas 从 ScreenSpaceOverlay 切到 ScreenSpaceCamera — 这一步是必须的，
    ///      因为 Overlay 画布由引擎在所有相机之后直接合成到后台缓冲，完全不经过相机，
    ///      任何基于相机的后处理都抓不到它。
    ///   2) 在 OnRenderImage 里用 RetroPixelPost.shader 做一次全屏 Blit。
    ///
    /// 关闭时会把画布的渲染模式原样还原，所以运行时可以随意来回切，用来做 A/B 对比。
    /// 热键：F9 = 开关，F10 = 循环预设。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class RetroPixelPost : MonoBehaviour
    {
        public enum Preset
        {
            关 = 0,
            轻 = 1,
            经典 = 2,
            重 = 3,
            像素块 = 4,
            纯像素 = 5,
        }

        // ---------------- 运行期静态入口（给 FormHost 等创建画布的地方用）----------------

        /// <summary>当前生效的实例，没有则为 null。</summary>
        public static RetroPixelPost Current { get; private set; }

        /// <summary>
        /// 运行期新建根 Canvas 时调用：如果后处理正开着，就把它切成相机模式。
        /// 对嵌套 Canvas 无副作用（嵌套 Canvas 的 renderMode 本来就会被忽略）。
        /// </summary>
        public static void Configure(Canvas canvas)
        {
            var self = Current;
            if (self == null || canvas == null || !canvas.isRootCanvas)
            {
                return;
            }

            // 只在效果真正开着的时候才切画布模式。
            // 关掉状态下切过去是有害的：全项目多处 RectTransformUtility 按 Overlay 传 null 相机，
            // 画布一旦变成相机模式，拖拽选目标、指向箭头、飘字都会错位。
            if (!self.m_PostEnabled)
            {
                return;
            }

            self.ConvertCanvas(canvas);
        }

        // ---------------- 可调参数 ----------------

        [Header("总开关")]
        [SerializeField] private bool m_PostEnabled = true;

        [Header("预设")]
        [SerializeField] private Preset m_Preset = Preset.纯像素;

        [Header("热键")]
        [SerializeField] private bool m_Hotkeys = true;
        [SerializeField] private bool m_ShowHud = true;

        [Header("L1 扫描线 / 荫罩")]
        [SerializeField, Range(0.05f, 2f)] private float m_ScanlineDensity = 0.5f;
        [SerializeField, Range(0f, 1f)] private float m_ScanlineStrength = 0.3f;
        [SerializeField, Range(0f, 1f)] private float m_GrilleStrength = 0.08f;

        [Header("L2 像素格")]
        [SerializeField, Range(0f, 1f)] private float m_CellStrength = 0f;
        [SerializeField] private float m_CellCount = 270f;

        [Header("L3 桶形畸变")]
        [SerializeField, Range(0f, 0.25f)] private float m_Barrel = 0.015f;
        [SerializeField, Range(0.001f, 0.3f)] private float m_Feather = 0.02f;

        [Header("L4 色散")]
        [SerializeField, Range(0f, 6f)] private float m_Chroma = 0.6f;

        [Header("L5 Bloom")]
        [SerializeField, Range(0f, 1f)] private float m_Bloom = 0.18f;
        [SerializeField, Range(0f, 1f)] private float m_BloomThreshold = 0.6f;

        [Header("L6 噪点")]
        [SerializeField, Range(0f, 0.3f)] private float m_Grain = 0.018f;

        [Header("调色")]
        [SerializeField, Range(0.5f, 2f)] private float m_Contrast = 1.02f;
        [SerializeField, Range(0f, 2f)] private float m_Saturation = 1.0f;
        [SerializeField, Range(-0.3f, 0.3f)] private float m_Brightness = 0f;
        [SerializeField, Range(0f, 1f)] private float m_Vignette = 0.12f;

        [Header("可选：真·像素化（会毁字）")]
        [SerializeField, Range(0f, 1f)] private float m_PixelateStrength = 1f;
        [SerializeField] private float m_PixelateRes = 540f;

        [Header("资源")]
        [Tooltip("直接引用 shader 资源。不要只依赖 Shader.Find —— 打包时没被任何材质引用的 shader 会被剥离，运行时就成了黑屏。")]
        [SerializeField] private Shader m_Shader;

        // ---------------- 内部状态 ----------------

        private const string kShaderName = "TurnCard/RetroPixelPost";

        private Camera m_Camera;
        private Material m_Material;
        private float m_RescanTimer = 0.5f;

        // 记录被我们改过的画布，关闭时还原
        private readonly Dictionary<Canvas, RenderMode> m_OriginalModes =
            new Dictionary<Canvas, RenderMode>();

        private readonly Dictionary<Canvas, Camera> m_OriginalCameras =
            new Dictionary<Canvas, Camera>();

        // ---------------- 生命周期 ----------------

        private void Awake()
        {
            m_Camera = GetComponent<Camera>();
            EnsureMaterial();
            ApplyPreset(m_Preset, false);
        }

        private void OnEnable()
        {
            Current = this;
            EnsureMaterial();

            if (m_PostEnabled)
            {
                EnterCameraCanvasMode();
            }
        }

        private void OnDisable()
        {
            RestoreCanvasMode();

            if (Current == this)
            {
                Current = null;
            }
        }

        private void OnDestroy()
        {
            RestoreCanvasMode();

            if (m_Material != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(m_Material);
                }
                else
                {
                    DestroyImmediate(m_Material);
                }

                m_Material = null;
            }
        }

        private void Update()
        {
            // 界面可能在开启之后才被创建出来（流程界面、调试台、弹窗…）。
            // 低频补扫：漏掉一个根画布，那块 UI 就不会被后处理，画面会出现"看得到却不过滤镜"的区域。
            if (m_PostEnabled)
            {
                m_RescanTimer -= Time.unscaledDeltaTime;

                if (m_RescanTimer <= 0f)
                {
                    m_RescanTimer = 0.5f;
                    EnterCameraCanvasMode();
                }
            }

            if (!m_Hotkeys)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.F9))
            {
                SetEnabled(!m_PostEnabled);
            }

            if (Input.GetKeyDown(KeyCode.F10))
            {
                var next = (int)m_Preset + 1;
                if (next > (int)Preset.纯像素)
                {
                    next = 0;
                }

                ApplyPreset((Preset)next, true);
            }
        }

        // ---------------- 对外 API ----------------

        public bool IsEnabled
        {
            get { return m_PostEnabled; }
        }

        public void SetEnabled(bool value)
        {
            if (m_PostEnabled == value)
            {
                return;
            }

            m_PostEnabled = value;

            if (value)
            {
                EnterCameraCanvasMode();
            }
            else
            {
                RestoreCanvasMode();
            }
        }

        public void SetIntensity(float value)
        {
            m_PostEnabled = value > 0.001f;

            if (m_Material != null)
            {
                m_Material.SetFloat("_Intensity", Mathf.Clamp01(value));
            }
        }

        /// <summary>切换预设，并立即生效。</summary>
        public void ApplyPreset(Preset preset, bool pushToMaterial = true)
        {
            m_Preset = preset;

            // 像素化默认关闭, 只有「纯像素」分支会单独打开它。
            // 不做这行的话, 从「纯像素」切回 CRT 预设时会把像素化一起带过去。
            m_PixelateStrength = 0f;

            switch (preset)
            {
                case Preset.关:
                    m_PostEnabled = false;
                    break;

                case Preset.轻:
                    m_PostEnabled = true;
                    m_ScanlineDensity = 0.5f;
                    m_ScanlineStrength = 0.15f;
                    m_GrilleStrength = 0.05f;
                    m_CellStrength = 0f;
                    m_Barrel = 0.008f;
                    m_Chroma = 0.3f;
                    m_Bloom = 0.12f;
                    m_BloomThreshold = 0.62f;
                    m_Grain = 0.01f;
                    m_Contrast = 1.0f;
                    m_Saturation = 1.0f;
                    m_Vignette = 0.08f;
                    break;

                case Preset.经典:
                    m_PostEnabled = true;
                    m_ScanlineDensity = 0.5f;
                    m_ScanlineStrength = 0.3f;
                    m_GrilleStrength = 0.08f;
                    m_CellStrength = 0f;
                    m_Barrel = 0.015f;
                    m_Chroma = 0.6f;
                    m_Bloom = 0.18f;
                    m_BloomThreshold = 0.6f;
                    m_Grain = 0.018f;
                    m_Contrast = 1.02f;
                    m_Saturation = 1.0f;
                    m_Vignette = 0.12f;
                    break;

                case Preset.重:
                    m_PostEnabled = true;
                    m_ScanlineDensity = 0.5f;
                    m_ScanlineStrength = 0.5f;
                    m_GrilleStrength = 0.18f;
                    m_CellStrength = 0f;
                    m_Barrel = 0.04f;
                    m_Chroma = 1.2f;
                    m_Bloom = 0.28f;
                    m_BloomThreshold = 0.55f;
                    m_Grain = 0.035f;
                    m_Contrast = 1.06f;
                    m_Saturation = 1.02f;
                    m_Vignette = 0.22f;
                    break;

                case Preset.像素块:
                    m_PostEnabled = true;
                    m_ScanlineDensity = 0.5f;
                    m_ScanlineStrength = 0.2f;
                    m_GrilleStrength = 0.06f;
                    m_CellStrength = 0.45f;
                    m_Barrel = 0f;
                    m_Chroma = 0.4f;
                    m_Bloom = 0.12f;
                    m_BloomThreshold = 0.62f;
                    m_Grain = 0.02f;
                    m_Contrast = 1.02f;
                    m_Saturation = 1.0f;
                    m_Vignette = 0.1f;
                    break;

                case Preset.纯像素:
                    // 只要像素块, CRT 那一套全部归零
                    m_PostEnabled = true;
                    m_ScanlineStrength = 0f;
                    m_GrilleStrength = 0f;
                    m_CellStrength = 0f;
                    m_Barrel = 0f;
                    m_Feather = 0.001f;
                    m_Chroma = 0f;
                    m_Bloom = 0f;
                    m_Grain = 0f;
                    m_Contrast = 1f;
                    m_Saturation = 1f;
                    m_Brightness = 0f;
                    m_Vignette = 0f;
                    m_PixelateStrength = 1f;
                    // m_PixelateRes 不在这里赋值: 保留当前值, 让你用滑杆直接调块大小
                    break;
            }

            if (pushToMaterial)
            {
                PushToMaterial();

                if (m_PostEnabled)
                {
                    EnterCameraCanvasMode();
                }
                else
                {
                    RestoreCanvasMode();
                }
            }
        }

        // ---------------- 渲染 ----------------

        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!m_PostEnabled || m_Material == null)
            {
                Graphics.Blit(src, dst);
                return;
            }

            PushToMaterial();
            Graphics.Blit(src, dst, m_Material);
        }

        private void EnsureMaterial()
        {
            if (m_Material != null)
            {
                return;
            }

            var shader = m_Shader != null ? m_Shader : Shader.Find(kShaderName);

            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("[RetroPixelPost] 找不到 shader " + kShaderName + "，后处理将被跳过。");
                return;
            }

            m_Material = new Material(shader);
            m_Material.hideFlags = HideFlags.HideAndDontSave;

            // Linear 色彩空间下, 调色必须在感知空间做, 否则暗部会被压成纯黑
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                m_Material.EnableKeyword("TC_LINEAR");
            }
            else
            {
                m_Material.DisableKeyword("TC_LINEAR");
            }
        }

        public void PushToMaterial()
        {
            if (m_Material == null)
            {
                return;
            }

            m_Material.SetFloat("_Intensity", m_PostEnabled ? 1f : 0f);
            m_Material.SetFloat("_ScanlineDensity", m_ScanlineDensity);
            m_Material.SetFloat("_ScanlineStrength", m_ScanlineStrength);
            m_Material.SetFloat("_GrilleStrength", m_GrilleStrength);
            m_Material.SetFloat("_CellStrength", m_CellStrength);
            m_Material.SetFloat("_CellCount", Mathf.Max(m_CellCount, 1f));
            m_Material.SetFloat("_Barrel", m_Barrel);
            m_Material.SetFloat("_Feather", m_Feather);
            m_Material.SetFloat("_Chroma", m_Chroma);
            m_Material.SetFloat("_Bloom", m_Bloom);
            m_Material.SetFloat("_BloomThreshold", m_BloomThreshold);
            m_Material.SetFloat("_Grain", m_Grain);
            m_Material.SetFloat("_Contrast", m_Contrast);
            m_Material.SetFloat("_Saturation", m_Saturation);
            m_Material.SetFloat("_Brightness", m_Brightness);
            m_Material.SetFloat("_Vignette", m_Vignette);
            m_Material.SetFloat("_PixelateStrength", m_PixelateStrength);
            m_Material.SetFloat("_PixelateRes", Mathf.Max(m_PixelateRes, 16f));
        }

        // ---------------- 画布模式转换 ----------------

        private void EnterCameraCanvasMode()
        {
            var canvases = FindObjectsOfType<Canvas>(true);

            for (int i = 0; i < canvases.Length; i++)
            {
                var c = canvases[i];

                if (c == null || !c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay)
                {
                    continue;
                }

                ConvertCanvas(c);
            }
        }

        private void ConvertCanvas(Canvas canvas)
        {
            if (canvas == null || !canvas.isRootCanvas)
            {
                return;
            }

            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                return;
            }

            if (!m_OriginalModes.ContainsKey(canvas))
            {
                m_OriginalModes[canvas] = canvas.renderMode;
                m_OriginalCameras[canvas] = canvas.worldCamera;
            }

            canvas.worldCamera = m_Camera;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;

            // 相机模式下画布默认距离 100，对于 2D 正交相机需要显式放在近远裁剪面之间
            canvas.planeDistance = Mathf.Clamp(
                canvas.planeDistance, m_Camera.nearClipPlane + 1f, m_Camera.farClipPlane - 1f);
        }

        private void RestoreCanvasMode()
        {
            if (m_OriginalModes.Count == 0)
            {
                return;
            }

            foreach (var pair in m_OriginalModes)
            {
                var canvas = pair.Key;

                if (canvas == null)
                {
                    continue;
                }

                Camera originalCamera;
                m_OriginalCameras.TryGetValue(canvas, out originalCamera);

                canvas.worldCamera = originalCamera;
                canvas.renderMode = pair.Value;
            }

            m_OriginalModes.Clear();
            m_OriginalCameras.Clear();
        }

        // ---------------- 调试 HUD ----------------

        private void OnGUI()
        {
            if (!m_ShowHud)
            {
                return;
            }

            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                normal = { textColor = m_PostEnabled ? new Color(0.55f, 1f, 0.6f) : new Color(1f, 1f, 1f, 0.75f) },
            };

            string state = m_PostEnabled ? "ON " : "OFF";
            GUI.Label(new Rect(12f, 10f, 620f, 24f),
                "RetroPixelPost: " + state + "   预设=" + m_Preset + "   [F9] 开关  [F10] 换预设", style);
        }
    }
}
