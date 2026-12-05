using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using TurnCard.Game.UI;
using TurnCard.UIBind;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 生成流程类界面（主菜单 / 卡牌网格 / 卡牌列表）的预制体，并回填 UIBind 的绑定半身脚本。
    ///
    /// 与 <see cref="BattleFormPrefabBuilder"/> 的差别：**不覆盖已存在的界面逻辑脚本**。
    /// UIBind 自带的 CreateUIScript 会把正常脚本整个重写成模板，这里的界面逻辑是手写的，
    /// 所以只生成 &lt;类名&gt;.Components.cs（字段 + InitComponents + OnCreate）。
    ///
    /// 预制体放在 Resources/UI/Flow/ 下：UIBind 的 UIPrefabInfo.Make 要求路径在
    /// Resources/UI/ 的子目录里（它取第二段作为模块名），放在 UI/ 根目录会解析失败。
    ///
    /// 两条硬规则：
    /// <list type="number">
    /// <item>预制体已存在就不重建，只补齐缺失的绑定并同步绑定脚本（手工调过的布局不会被覆盖）。</item>
    /// <item>所有 .cs 都写完之后才 Refresh：中途 ImportAsset 会触发脚本重编译，把生成流程打断。</item>
    /// </list>
    /// </summary>
    public static class FlowPrefabBuilder
    {
        private const string PrefabFolder = "Assets/Game/Resources/UI/Flow";
        private const string ScriptFolder = "Assets/Game/Scripts/UI";
        private const string ScriptNamespace = "TurnCard.Game.UI";

        private const string MenuPrefabPath = PrefabFolder + "/MenuScreenWindow.prefab";
        private const string CardGridPrefabPath = PrefabFolder + "/CardGridScreenWindow.prefab";
        private const string CardListPrefabPath = PrefabFolder + "/CardListViewScreenWindow.prefab";
        private const string DevModePrefabPath = PrefabFolder + "/DevModeScreenWindow.prefab";
        private const string DesignerPrefabPath = PrefabFolder + "/DesignerScreenWindow.prefab";
        private const string SettingsPrefabPath = PrefabFolder + "/SettingsScreenWindow.prefab";

        private static readonly Bind[] SettingsBinds =
        {
            new Bind("txtTitle", typeof(TextMeshProUGUI)),
            new Bind("txtSubtitle", typeof(TextMeshProUGUI)),
            new Bind("goButtons", typeof(RectTransform)),
            new Bind("btnTemplate", typeof(Button)),
        };

        private static readonly Bind[] MenuBinds =
        {
            new Bind("txtTitle", typeof(TextMeshProUGUI)),
            new Bind("txtSubtitle", typeof(TextMeshProUGUI)),
            new Bind("goButtons", typeof(RectTransform)),
            new Bind("btnTemplate", typeof(Button)),
        };

        private static readonly Bind[] CardGridBinds =
        {
            new Bind("txtTitle", typeof(TextMeshProUGUI)),
            new Bind("txtSubtitle", typeof(TextMeshProUGUI)),
            new Bind("goCards", typeof(RectTransform)),
            new Bind("goBottom", typeof(RectTransform)),
            new Bind("btnTemplate", typeof(Button)),
            new Bind("txtHint", typeof(TextMeshProUGUI)),
        };

        private static readonly Bind[] CardListBinds =
        {
            new Bind("btnOverlay", typeof(Button)),
            new Bind("goPanel", typeof(RectTransform)),
            new Bind("txtTitle", typeof(TextMeshProUGUI)),
            new Bind("txtSubtitle", typeof(TextMeshProUGUI)),
            new Bind("btnClose", typeof(Button)),
            new Bind("scrollList", typeof(ScrollRect)),
            new Bind("goContent", typeof(RectTransform)),
        };

        /// <summary>
        /// 开发者模式：两阶段（卡组构建 / 敌人选择），每阶段左右两列。
        /// 卡牌与敌人的摆放坐标在运行时算，这里只提供容器与六个滚动区。
        /// </summary>
        private static readonly Bind[] DevModeBinds =
        {
            new Bind("txtTitle", typeof(TextMeshProUGUI)),
            new Bind("txtSubtitle", typeof(TextMeshProUGUI)),
            new Bind("txtStepDeck", typeof(TextMeshProUGUI)),
            new Bind("txtStepEnemy", typeof(TextMeshProUGUI)),
            new Bind("goStageDeck", typeof(RectTransform)),
            new Bind("goStageEnemy", typeof(RectTransform)),
            new Bind("goPoolPanel", typeof(RectTransform)),
            new Bind("txtPoolHeader", typeof(TextMeshProUGUI)),
            new Bind("scrollPool", typeof(ScrollRect)),
            new Bind("goPoolContent", typeof(RectTransform)),
            new Bind("goDeckPanel", typeof(RectTransform)),
            new Bind("txtDeckHeader", typeof(TextMeshProUGUI)),
            new Bind("scrollDeck", typeof(ScrollRect)),
            new Bind("goDeckContent", typeof(RectTransform)),
            new Bind("goEnemyPanel", typeof(RectTransform)),
            new Bind("txtEnemyHeader", typeof(TextMeshProUGUI)),
            new Bind("scrollEnemy", typeof(ScrollRect)),
            new Bind("goEnemyContent", typeof(RectTransform)),
            new Bind("goPickPanel", typeof(RectTransform)),
            new Bind("txtPickHeader", typeof(TextMeshProUGUI)),
            new Bind("scrollPick", typeof(ScrollRect)),
            new Bind("goPickContent", typeof(RectTransform)),
            new Bind("btnBack", typeof(Button)),
            new Bind("btnPrev", typeof(Button)),
            new Bind("btnNext", typeof(Button)),
            new Bind("txtHint", typeof(TextMeshProUGUI)),
            new Bind("goDragLayer", typeof(RectTransform)),
            new Bind("btnDesigner", typeof(Button)),
        };

        /// <summary>
        /// 设计者模式：左侧对象列表 + 右侧属性面板，底部保存/关闭。
        /// 行与列表项由预制体里的模板在运行时克隆；输入框也在模板里配好。
        /// </summary>
        private static readonly Bind[] DesignerBinds =
        {
            new Bind("goPanel", typeof(RectTransform)),
            new Bind("txtTitle", typeof(TextMeshProUGUI)),
            new Bind("txtSubtitle", typeof(TextMeshProUGUI)),
            new Bind("txtStatus", typeof(TextMeshProUGUI)),
            new Bind("btnTabCards", typeof(Button)),
            new Bind("btnTabEnemies", typeof(Button)),
            new Bind("scrollList", typeof(ScrollRect)),
            new Bind("goListContent", typeof(RectTransform)),
            new Bind("btnItemTemplate", typeof(Button)),
            new Bind("scrollEdit", typeof(ScrollRect)),
            new Bind("goEditContent", typeof(RectTransform)),
            new Bind("goRowTemplate", typeof(RectTransform)),
            new Bind("btnSave", typeof(Button)),
            new Bind("btnClose", typeof(Button)),
            new Bind("btnTabPools", typeof(Button)),
            new Bind("btnAddGroup", typeof(Button)),
            new Bind("btnAddMember", typeof(Button)),
            new Bind("btnDeleteGroup", typeof(Button)),
            new Bind("goMemberTemplate", typeof(RectTransform)),
            new Bind("btnTabDeck", typeof(Button)),
            new Bind("btnAddStarter", typeof(Button)),
            new Bind("btnDeleteStarter", typeof(Button)),
            new Bind("goStarterPanel", typeof(RectTransform)),
            new Bind("txtStarterPoolHeader", typeof(TextMeshProUGUI)),
            new Bind("scrollStarterPool", typeof(ScrollRect)),
            new Bind("goStarterPoolContent", typeof(RectTransform)),
            new Bind("txtStarterDeckHeader", typeof(TextMeshProUGUI)),
            new Bind("scrollStarterDeck", typeof(ScrollRect)),
            new Bind("goStarterDeckContent", typeof(RectTransform)),
            new Bind("btnTabIntent", typeof(Button)),
            new Bind("btnAddIntent", typeof(Button)),
            new Bind("btnDeleteIntent", typeof(Button)),
            new Bind("btnIntentUp", typeof(Button)),
            new Bind("btnIntentDown", typeof(Button)),
        };

        [MenuItem("Tools/TurnCard/生成流程界面预制体", priority = 211)]
        public static void BuildAll()
        {
            Debug.Log("[流程预制体] 完成：\n" + BuildAllReport());
        }

        /// <summary>
        /// 生成并返回一份报告（命令行 / execute_code 里可直接拿到结果，不用翻 Console）。
        /// </summary>
        public static string BuildAllReport()
        {
            if (!Directory.Exists(PrefabFolder))
            {
                Directory.CreateDirectory(PrefabFolder);
                AssetDatabase.Refresh();
            }

            var outputs = new List<PrefabOutput>
            {
                EnsurePrefab(MenuPrefabPath, "MenuScreen", BuildMenuHierarchy, MenuBinds),
                EnsurePrefab(CardGridPrefabPath, "CardGridScreen", BuildCardGridHierarchy, CardGridBinds),
                EnsurePrefab(CardListPrefabPath, "CardListViewScreen", BuildCardListHierarchy, CardListBinds),
                EnsurePrefab(DevModePrefabPath, "DevModeScreen", BuildDevModeHierarchy, DevModeBinds),
                EnsurePrefab(DesignerPrefabPath, "DesignerScreen", BuildDesignerHierarchy, DesignerBinds),
                EnsurePrefab(SettingsPrefabPath, "SettingsScreen", BuildSettingsHierarchy, SettingsBinds),
            };

            var report = new StringBuilder();
            // 全部写完之后再统一刷新，避免中途域重载打断生成
            foreach (PrefabOutput output in outputs)
            {
                if (output == null)
                {
                    continue;
                }

                // 绑定不全就绝不写脚本：写出去会把手写的界面逻辑变成一堆「找不到字段」的编译错误
                if (output.Names.Count != output.Expected)
                {
                    report.AppendLine(output.ClassName + " -> 未写脚本，绑定不全 " +
                                      output.Names.Count + "/" + output.Expected + " [" +
                                      string.Join(", ", output.Names.ToArray()) + "]");
                    continue;
                }

                WriteComponentsScript(output);
                report.AppendLine(output.ClassName + " -> " +
                                  (output.Names.Count == 0
                                      ? "(无绑定)"
                                      : string.Join(", ", output.Names.ToArray())));
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return report.ToString();
        }

        /// <summary>
        /// 不重建已有预制体，只补齐缺失绑定并取回绑定表。
        ///
        /// 关键点：不能直接 AddComponent&lt;UIBindMono&gt;。UIBindMono.OnEnable 会调
        /// UIPrefabInfo.Make 解析路径，而 LoadPrefabContents 打开的对象解析不出路径
        /// （IsPartOfPrefabAsset / PrefabStage 全为 false），解析失败就 DestroyImmediate 自毁。
        /// 所以先把根节点失活（失活时 AddComponent 不触发 OnEnable），手动写好 PrefabInfo 与绑定表，
        /// 再激活、保存。
        /// </summary>
        private static PrefabOutput EnsurePrefab(string path, string className,
            Func<GameObject> buildHierarchy, Bind[] binds)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                // 快路径：绑定已经正确就什么都不做。
                // 预制体一旦进 LoadPrefabContents 就会重新保存，白白制造 diff。
                PrefabOutput cached = TryReadBindings(existing, className, binds);
                if (cached != null)
                {
                    Debug.Log("[流程预制体] 布局与绑定都是最新的，跳过：" + path);
                    return cached;
                }

                Debug.Log("[流程预制体] 已存在但绑定不全，进入预制体上下文补齐：" + path);
            }
            else
            {
                GameObject root = buildHierarchy();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                UnityEngine.Object.DestroyImmediate(root);
                Debug.Log("[流程预制体] 新建 " + path);
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            bool wasActive = contents.activeSelf;
            try
            {
                contents.SetActive(false);

                var mono = contents.GetComponent<UIBindMono>();
                bool dirty = existing == null || !wasActive;
                if (mono == null)
                {
                    mono = contents.AddComponent<UIBindMono>();
                    dirty = true;
                }

                if (mono.PrefabInfo == null)
                {
                    mono.PrefabInfo = MakePrefabInfo(className);
                }

                dirty |= EnsureBindings(mono, contents, className, binds);

                if (mono.UIObjectsArray.Count != binds.Length)
                {
                    Debug.LogError("[流程预制体] " + className + " 绑定数量不对：期望 " +
                                   binds.Length + "，实际 " + mono.UIObjectsArray.Count +
                                   "（[" + string.Join(",", mono.UIObjectsName.ToArray()) + "]）");
                }

                contents.SetActive(wasActive);
                if (dirty)
                {
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                }

                return new PrefabOutput
                {
                    ClassName = className,
                    Expected = binds.Length,
                    HashCode = mono.GetHashCode(),
                    Names = new List<string>(mono.UIObjectsName),
                    TypeNames = GetTypeNames(mono),
                };
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        /// <summary>
        /// 直接读预制体资产上的绑定表（资产上的组件不会触发 OnEnable，所以不会被自毁）。
        /// 绑定与预期完全一致时返回快照，否则返回 null 表示需要进上下文修。
        /// </summary>
        private static PrefabOutput TryReadBindings(GameObject prefab, string className, Bind[] binds)
        {
            var mono = prefab.GetComponent<UIBindMono>();
            if (mono == null || mono.UIObjectsArray.Count != binds.Length ||
                mono.UIObjectsName.Count != binds.Length)
            {
                return null;
            }

            for (int i = 0; i < binds.Length; i++)
            {
                if (mono.UIObjectsName[i] != binds[i].Name)
                {
                    return null;
                }

                UnityEngine.Object bound = mono.UIObjectsArray[i];
                if (bound == null)
                {
                    return null;
                }

                System.Type expected = binds[i].Type ?? typeof(GameObject);
                if (!expected.IsInstanceOfType(bound))
                {
                    return null;
                }
            }

            return new PrefabOutput
            {
                ClassName = className,
                Expected = binds.Length,
                HashCode = mono.GetHashCode(),
                Names = new List<string>(mono.UIObjectsName),
                TypeNames = GetTypeNames(mono),
            };
        }

        /// <summary>
        /// 手动构造 UIBind 的预制体信息（等价于 UIPrefabInfo.Make 正常路径下的结果）。
        /// 只在编辑器面板展示与「重新绑定」时用到，运行时不依赖它。
        /// </summary>
        private static UIPrefabInfo MakePrefabInfo(string className)
        {
            return new UIPrefabInfo
            {
                ScriptName = className,
                PrefabName = className + "Window",
                ModuleName = "Flow",
                ClipPath = "Flow/",
                AssetPath = "Flow/" + className + "Window",
                NormalScriptPath = ScriptFolder + "/" + className + ".cs",
                ComponentScriptPath = ScriptFolder + "/" + className + ".Components.cs",
                IsCommon = false,
                PrefabType = UIPrefabInfo.UIPrefabType.Window,
                IsCreateByUIBind = true,
            };
        }

        /// <summary>只补缺失项：已经绑好的不重复登记（UIBindMono.AddOrRemove 对重复项是「取消绑定」）。</summary>
        private static bool EnsureBindings(UIBindMono mono, GameObject contents, string className,
            Bind[] binds)
        {
            bool changed = false;
            foreach (Bind bind in binds)
            {
                if (mono.GetObjectByName(bind.Name) != null)
                {
                    continue;
                }

                string nodeName = string.IsNullOrEmpty(bind.Node) ? bind.Name : bind.Node;
                Transform node = FindDeep(contents.transform, nodeName);
                if (node == null)
                {
                    Debug.LogError("[流程预制体] " + className + " 找不到节点 " + nodeName);
                    continue;
                }

                UnityEngine.Object target = bind.Type == null
                    ? (UnityEngine.Object)node.gameObject
                    : node.GetComponent(bind.Type);
                if (target == null)
                {
                    Debug.LogError("[流程预制体] " + className + " 节点 " + nodeName +
                                   " 上没有 " + bind.Type.Name);
                    continue;
                }

                mono.AddOrRemove(target, bind.Name);
                changed = true;
                Debug.Log("[流程预制体] " + className + " 补绑定 " + bind.Name);
            }

            return changed;
        }

        private static List<string> GetTypeNames(UIBindMono mono)
        {
            var names = new List<string>(mono.UIObjectsArray.Count);
            foreach (UnityEngine.Object obj in mono.UIObjectsArray)
            {
                names.Add(obj.GetType().ToString());
            }

            return names;
        }

        private static void WriteComponentsScript(PrefabOutput output)
        {
            string path = ScriptFolder + "/" + output.ClassName + ".Components.cs";

            var sb = new StringBuilder();
            sb.AppendLine("using UnityEngine;");
            sb.AppendLine("using UnityEngine.UI;");
            sb.AppendLine("using TurnCard.UIBind;");
            sb.AppendLine();
            sb.AppendLine("namespace " + ScriptNamespace);
            sb.AppendLine("{");
            sb.AppendLine("    /// <summary>");
            sb.AppendLine("    /// 生成的窗口脚本。InitComponents 里的绑定由 UIBind 自动维护，不要手改标记区域。");
            sb.AppendLine("    /// 结构与 UIBind 的 WindowComponentTemplate 一致；基类在 " +
                          output.ClassName + ".cs 里声明。");
            sb.AppendLine("    /// </summary>");
            sb.AppendLine("    public partial class " + output.ClassName);
            sb.AppendLine("    {");
            sb.AppendLine("        #region (禁止编辑)自动生成变量");
            sb.AppendLine("        // HashCode:" + output.HashCode);
            for (int i = 0; i < output.Names.Count; i++)
            {
                sb.AppendLine("        protected " + output.TypeNames[i] + " " + output.Names[i] + ";");
            }

            sb.AppendLine("        #endregion (禁止编辑)自动生成变量");
            sb.AppendLine();
            sb.AppendLine("        protected override void OnCreate()");
            sb.AppendLine("        {");
            sb.AppendLine("            InitComponents();");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        private void InitComponents()");
            sb.AppendLine("        {");
            sb.AppendLine("            UIBindMono quickUI = RectTransform.GetComponent<UIBindMono>();");
            sb.AppendLine();
            sb.AppendLine("            #region (禁止编辑)自动生成绑定");
            for (int i = 0; i < output.Names.Count; i++)
            {
                sb.AppendLine("            " + output.Names[i] + " = quickUI.UIObjectsArray[" + i +
                              "] as " + output.TypeNames[i] + ";");
            }

            sb.AppendLine("            #endregion (禁止编辑)自动生成绑定");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            string content = sb.ToString();
            if (File.Exists(path) && File.ReadAllText(path) == content)
            {
                return;   // 内容没变就不写，避免无意义的时间戳变化
            }

            File.WriteAllText(path, content, new UTF8Encoding(false));
            Debug.Log("[流程预制体] 已写入 " + path);
        }

        // ---------------------------------------------------------------- 主菜单

        /// <summary>标题 + 副标题 + 一列按钮。主菜单 / 地图 / 营地 / 结算都用它。</summary>
        private static GameObject BuildMenuHierarchy()
        {
            var root = CreateRoot("MenuScreenWindow", new Color(0.07f, 0.075f, 0.09f));

            UiFactory.CreateLabel(root.transform, "txtTitle", string.Empty, 64f, Color.white,
                new Vector2(1200f, 90f), new Vector2(0.5f, 1f), new Vector2(0f, -110f));

            UiFactory.CreateLabel(root.transform, "txtSubtitle", string.Empty, 26f,
                new Color(0.75f, 0.78f, 0.86f), new Vector2(1400f, 40f),
                new Vector2(0.5f, 1f), new Vector2(0f, -190f));

            RectTransform buttons = UiFactory.CreateRect(root.transform, "goButtons");
            buttons.anchorMin = new Vector2(0.5f, 0.5f);
            buttons.anchorMax = new Vector2(0.5f, 0.5f);
            buttons.sizeDelta = new Vector2(720f, 600f);
            buttons.anchoredPosition = new Vector2(0f, -80f);

            var layout = buttons.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateButtonTemplate(buttons, 700f, 72f, 30f).gameObject.SetActive(false);
            return root;
        }

        // ------------------------------------------------------------ 设置

        /// <summary>模态设置窗：半透明遮罩 + 居中面板 + 一列按钮（保存/退出/返回）。</summary>
        private static GameObject BuildSettingsHierarchy()
        {
            // 全屏遮罩：挡住后面界面的点击
            var root = CreateRoot("SettingsScreenWindow", new Color(0f, 0f, 0f, 0.62f));

            // 暗金外框 + 深色面板
            UiFactory.CreateBox(root.transform, "goFrame", new Color(0.34f, 0.26f, 0.15f, 1f),
                new Vector2(844f, 664f), new Vector2(0.5f, 0.5f), Vector2.zero);

            RectTransform panel = UiFactory.CreateBox(root.transform, "goPanel",
                new Color(0.09f, 0.095f, 0.12f, 1f), new Vector2(820f, 640f),
                new Vector2(0.5f, 0.5f), Vector2.zero);

            UiFactory.CreateLabel(panel, "txtTitle", string.Empty, 52f, Color.white,
                new Vector2(700f, 70f), new Vector2(0.5f, 1f), new Vector2(0f, -66f));

            UiFactory.CreateLabel(panel, "txtSubtitle", string.Empty, 22f,
                new Color(0.72f, 0.75f, 0.82f), new Vector2(720f, 40f),
                new Vector2(0.5f, 1f), new Vector2(0f, -132f));

            RectTransform buttons = UiFactory.CreateRect(panel, "goButtons");
            buttons.anchorMin = new Vector2(0.5f, 0.5f);
            buttons.anchorMax = new Vector2(0.5f, 0.5f);
            buttons.sizeDelta = new Vector2(680f, 420f);
            buttons.anchoredPosition = new Vector2(0f, -46f);

            var layout = buttons.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateButtonTemplate(buttons, 620f, 68f, 28f).gameObject.SetActive(false);
            return root;
        }

        // ------------------------------------------------------------ 卡牌网格

        /// <summary>标题 + 卡牌区 + 底部按钮条 + 提示。奖励三选一 / 商店货架都用它。</summary>
        private static GameObject BuildCardGridHierarchy()
        {
            var root = CreateRoot("CardGridScreenWindow", new Color(0.06f, 0.065f, 0.08f));

            UiFactory.CreateLabel(root.transform, "txtTitle", string.Empty, 56f, Color.white,
                new Vector2(1400f, 80f), new Vector2(0.5f, 1f), new Vector2(0f, -80f));

            UiFactory.CreateLabel(root.transform, "txtSubtitle", string.Empty, 24f,
                new Color(0.75f, 0.78f, 0.86f), new Vector2(1400f, 40f),
                new Vector2(0.5f, 1f), new Vector2(0f, -146f));

            RectTransform cards = UiFactory.CreateRect(root.transform, "goCards");
            cards.anchorMin = new Vector2(0.5f, 0.5f);
            cards.anchorMax = new Vector2(0.5f, 0.5f);
            cards.sizeDelta = new Vector2(1600f, 620f);
            cards.anchoredPosition = new Vector2(0f, -30f);

            RectTransform bottom = UiFactory.CreateRect(root.transform, "goBottom");
            bottom.anchorMin = new Vector2(0.5f, 0f);
            bottom.anchorMax = new Vector2(0.5f, 0f);
            bottom.sizeDelta = new Vector2(900f, 120f);
            bottom.anchoredPosition = new Vector2(0f, 130f);

            var layout = bottom.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 24f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            CreateButtonTemplate(bottom, 260f, 68f, 26f).gameObject.SetActive(false);

            UiFactory.CreateLabel(root.transform, "txtHint", string.Empty, 22f,
                new Color(0.62f, 0.65f, 0.72f), new Vector2(1400f, 34f),
                new Vector2(0.5f, 0f), new Vector2(0f, 66f));

            return root;
        }

        // ------------------------------------------------------------ 卡牌列表

        /// <summary>遮罩 + 面板 + 标题 + 退出按钮 + 滚动区。牌组 / 删牌 / 牌堆都用它。</summary>
        private static GameObject BuildCardListHierarchy()
        {
            var root = new GameObject("CardListViewScreenWindow", typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(1920f, 1080f);

            // 半透明遮罩：点空白处关闭
            RectTransform overlay = UiFactory.CreateBox(root.transform, "btnOverlay",
                new Color(0f, 0f, 0f, 0.72f), new Vector2(1920f, 1080f),
                new Vector2(0.5f, 0.5f), Vector2.zero);
            Stretch(overlay);
            var overlayButton = overlay.gameObject.AddComponent<Button>();
            overlayButton.transition = Selectable.Transition.None;
            overlayButton.targetGraphic = overlay.GetComponent<Image>();

            // 中央面板
            RectTransform panel = UiFactory.CreateBox(root.transform, "goPanel",
                new Color(0.09f, 0.10f, 0.13f, 0.98f), new Vector2(1560f, 880f),
                new Vector2(0.5f, 0.5f), Vector2.zero);

            // 面板本身吃掉点击，避免点到面板也关闭
            var blocker = panel.gameObject.AddComponent<Button>();
            blocker.transition = Selectable.Transition.None;
            blocker.targetGraphic = panel.GetComponent<Image>();

            UiFactory.CreateLabel(panel, "txtTitle", string.Empty, 42f, Color.white,
                new Vector2(1200f, 56f), new Vector2(0f, 1f), new Vector2(256f, -36f),
                TextAlignmentOptions.Left);

            UiFactory.CreateLabel(panel, "txtSubtitle", string.Empty, 22f,
                new Color(0.72f, 0.75f, 0.82f), new Vector2(1200f, 30f),
                new Vector2(0f, 1f), new Vector2(256f, -96f), TextAlignmentOptions.Left);

            // 退出：像素木板 + 叉号图标，钉在面板左上角（替换原来右上角的纯文字「关闭」）。
            // 尺寸与预制体保持一致：美术 58x18 @3x = 174x54，九宫格边 3。
            RectTransform close = UiFactory.CreateBox(panel, "btnClose", Color.white,
                new Vector2(174f, 54f), new Vector2(0f, 1f), new Vector2(56f, -35f));
            close.pivot = new Vector2(0f, 1f);

            var closeImage = close.GetComponent<Image>();
            closeImage.sprite = LoadUiSprite("btn_exit");
            closeImage.type = Image.Type.Sliced;

            var closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            closeButton.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(1.12f, 1.06f, 0.95f),
                pressedColor = new Color(0.92f, 0.88f, 0.82f),
                selectedColor = new Color(1.12f, 1.06f, 0.95f),
                disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };
            closeButton.spriteState = new SpriteState
            {
                pressedSprite = LoadUiSprite("btn_exit_pressed"),
            };

            RectTransform icon = UiFactory.CreateRect(close, "imgIcon");
            icon.anchorMin = new Vector2(0f, 0.5f);
            icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.anchoredPosition = new Vector2(40.5f, 0f);
            icon.sizeDelta = new Vector2(30f, 30f);
            var iconImage = icon.gameObject.AddComponent<Image>();
            iconImage.sprite = LoadUiSprite("icon_exit_x");
            iconImage.raycastTarget = false;

            var caption = UiFactory.CreateLabel(close, "txtCaption", "退出", 24f,
                new Color(0.996f, 0.949f, 0.82f), new Vector2(62f, 36f),
                new Vector2(0f, 0.5f), new Vector2(85.5f, 0f), TextAlignmentOptions.Left);
            caption.rectTransform.pivot = new Vector2(0f, 0.5f);
            caption.enableWordWrapping = false;

            RectTransform viewport = UiFactory.CreateRect(panel, "scrollList");
            viewport.anchorMin = new Vector2(0f, 0f);
            viewport.anchorMax = new Vector2(1f, 1f);
            viewport.offsetMin = new Vector2(30f, 30f);
            viewport.offsetMax = new Vector2(-30f, -110f);

            // RectMask2D 比 Mask 便宜，且不需要额外材质
            viewport.gameObject.AddComponent<RectMask2D>();

            // 手动排版：不用 GridLayoutGroup，避免它改写卡牌的 sizeDelta 导致「缩放两次」
            RectTransform content = UiFactory.CreateRect(viewport, "goContent");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.1f;
            scroll.scrollSensitivity = 40f;

            return root;
        }

        // ------------------------------------------------------------ 开发者模式

        /// <summary>
        /// 两阶段界面：① 卡组构建（左全牌池 / 右卡组），② 敌人选择（左全部 / 右已选）。
        /// 卡牌与敌人按数量在运行时摆，这里只给容器、滚动区和底部按钮。
        /// </summary>
        private static GameObject BuildDevModeHierarchy()
        {
            GameObject root = CreateRoot("DevModeScreenWindow", new Color(0.055f, 0.06f, 0.075f));

            RectTransform title = UiFactory.CreateLabel(root.transform, "txtTitle", "开发者模式", 52f,
                Color.white, new Vector2(640f, 64f), new Vector2(0f, 1f), Vector2.zero,
                TextAlignmentOptions.Left).rectTransform;
            Place(title, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f, -30f),
                new Vector2(640f, 64f));

            RectTransform subtitle = UiFactory.CreateLabel(root.transform, "txtSubtitle",
                "先搭卡组，再选敌人；确认后直接进入战斗", 24f, new Color(0.66f, 0.70f, 0.78f),
                new Vector2(900f, 36f), new Vector2(0f, 1f), Vector2.zero,
                TextAlignmentOptions.Left).rectTransform;
            Place(subtitle, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f, -98f),
                new Vector2(900f, 36f));

            RectTransform stepDeck = UiFactory.CreateLabel(root.transform, "txtStepDeck", "① 卡组构建",
                28f, Color.white, new Vector2(260f, 44f), new Vector2(1f, 1f), Vector2.zero).rectTransform;
            Place(stepDeck, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-340f, -104f),
                new Vector2(260f, 44f));

            RectTransform stepEnemy = UiFactory.CreateLabel(root.transform, "txtStepEnemy", "② 敌人选择",
                28f, new Color(0.48f, 0.51f, 0.58f), new Vector2(260f, 44f),
                new Vector2(1f, 1f), Vector2.zero).rectTransform;
            Place(stepEnemy, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-80f, -104f),
                new Vector2(260f, 44f));

            // 右上角：设计者模式（仅编辑器显示，运行时由 DevModeScreen 隐藏）
            CreateFlatButton(root.transform, "btnDesigner", "设计者模式", new Vector2(220f, 52f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -18f), 24f);

            // ① 卡组构建
            RectTransform stageDeck = UiFactory.CreateRect(root.transform, "goStageDeck");
            Stretch(stageDeck);

            RectTransform poolPanel = CreatePanel(stageDeck, "goPoolPanel",
                new Color(0.085f, 0.09f, 0.115f), new Vector2(1200f, 748f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -150f));
            CreatePanelHeader(poolPanel, "txtPoolHeader", "全牌池");
            CreateScrollPanel(poolPanel, "scrollPool", "goPoolContent");

            RectTransform deckPanel = CreatePanel(stageDeck, "goDeckPanel",
                new Color(0.085f, 0.09f, 0.115f), new Vector2(640f, 748f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -150f));
            CreatePanelHeader(deckPanel, "txtDeckHeader", "卡组 · 0 张");
            CreateScrollPanel(deckPanel, "scrollDeck", "goDeckContent");

            // ② 敌人选择
            RectTransform stageEnemy = UiFactory.CreateRect(root.transform, "goStageEnemy");
            Stretch(stageEnemy);

            RectTransform enemyPanel = CreatePanel(stageEnemy, "goEnemyPanel",
                new Color(0.085f, 0.09f, 0.115f), new Vector2(1200f, 748f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -150f));
            CreatePanelHeader(enemyPanel, "txtEnemyHeader", "全部敌人");
            CreateScrollPanel(enemyPanel, "scrollEnemy", "goEnemyContent");

            RectTransform pickPanel = CreatePanel(stageEnemy, "goPickPanel",
                new Color(0.085f, 0.09f, 0.115f), new Vector2(640f, 748f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -150f));
            CreatePanelHeader(pickPanel, "txtPickHeader", "已选敌人 · 0/3");
            CreateScrollPanel(pickPanel, "scrollPick", "goPickContent");

            stageEnemy.gameObject.SetActive(false);

            // 底部按钮与提示
            CreateFlatButton(root.transform, "btnBack", "返回主菜单", new Vector2(280f, 64f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(56f, 46f), 26f);

            Button prev = CreateFlatButton(root.transform, "btnPrev", "上一步", new Vector2(300f, 68f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-210f, 46f), 28f);
            prev.gameObject.SetActive(false);

            CreateFlatButton(root.transform, "btnNext", "下一步：选择敌人", new Vector2(400f, 68f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(190f, 46f), 28f);

            RectTransform hint = UiFactory.CreateLabel(root.transform, "txtHint", string.Empty, 22f,
                new Color(0.62f, 0.65f, 0.72f), new Vector2(1500f, 36f),
                new Vector2(0.5f, 0f), Vector2.zero).rectTransform;
            Place(hint, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 132f),
                new Vector2(1500f, 36f));

            // 拖拽层：放最后，保证拖起来的卡盖在所有面板之上
            RectTransform dragLayer = UiFactory.CreateRect(root.transform, "goDragLayer");
            Stretch(dragLayer);

            return root;
        }

        // ------------------------------------------------------------ 设计者模式

        /// <summary>
        /// 设计者模式：左列表 + 右属性面板。列表项与属性行都是模板，运行时按对象数量克隆。
        /// 输入框、加减按钮都配在模板里，运行时只填值、绑回调。
        /// </summary>
        private static GameObject BuildDesignerHierarchy()
        {
            GameObject root = CreateRoot("DesignerScreenWindow", new Color(0.025f, 0.028f, 0.035f));

            RectTransform panel = CreatePanel((RectTransform)root.transform, "goPanel",
                new Color(0.07f, 0.075f, 0.09f), new Vector2(1720f, 940f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);

            RectTransform title = UiFactory.CreateLabel(panel, "txtTitle", "设计者模式", 42f,
                Color.white, new Vector2(600f, 56f), new Vector2(0f, 1f), Vector2.zero,
                TextAlignmentOptions.Left).rectTransform;
            Place(title, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f),
                new Vector2(600f, 56f));

            RectTransform subtitle = UiFactory.CreateLabel(panel, "txtSubtitle",
                "调整卡牌与敌人的字段；保存写入 Generated 资产并立即生效", 20f,
                new Color(0.66f, 0.70f, 0.78f), new Vector2(1100f, 32f),
                new Vector2(0f, 1f), Vector2.zero, TextAlignmentOptions.Left).rectTransform;
            Place(subtitle, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -74f),
                new Vector2(1100f, 32f));

            CreateFlatButton(panel, "btnTabCards", "卡牌", new Vector2(220f, 50f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -120f), 24f);
            CreateFlatButton(panel, "btnTabEnemies", "敌人", new Vector2(220f, 50f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(260f, -120f), 24f);
            CreateFlatButton(panel, "btnTabPools", "怪物池", new Vector2(220f, 50f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(492f, -120f), 24f);
            CreateFlatButton(panel, "btnTabDeck", "初始卡组", new Vector2(220f, 50f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(724f, -120f), 24f);
            CreateFlatButton(panel, "btnTabIntent", "怪物意图", new Vector2(220f, 50f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(956f, -120f), 24f);

            RectTransform listPanel = CreatePanel(panel, "goListPanel",
                new Color(0.055f, 0.06f, 0.075f), new Vector2(440f, 640f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -186f));
            ScrollRect listScroll = CreateScrollArea(listPanel, "scrollList", "goListContent",
                new Vector2(10f, 64f), new Vector2(-20f, -10f));

            CreateFlatButton(listPanel, "btnAddGroup", "新建组合", new Vector2(200f, 46f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f, 10f), 22f);
            CreateFlatButton(listPanel, "btnAddStarter", "添加卡牌", new Vector2(200f, 46f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f, 10f), 22f);
            CreateFlatButton(listPanel, "btnAddIntent", "新增意图", new Vector2(200f, 46f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f, 10f), 22f);

            Button itemTemplate = CreateDesignerListItem((RectTransform)listScroll.content);
            itemTemplate.gameObject.SetActive(false);

            RectTransform editPanel = CreatePanel(panel, "goEditPanel",
                new Color(0.055f, 0.06f, 0.075f), new Vector2(1204f, 640f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(488f, -186f));
            ScrollRect editScroll = CreateScrollArea(editPanel, "scrollEdit", "goEditContent",
                new Vector2(12f, 76f), new Vector2(-20f, -10f));

            CreateFlatButton(editPanel, "btnAddMember", "添加成员", new Vector2(200f, 48f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 12f), 22f);
            CreateFlatButton(editPanel, "btnDeleteGroup", "删除组合", new Vector2(200f, 48f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(224f, 12f), 22f);
            CreateFlatButton(editPanel, "btnDeleteStarter", "删除条目", new Vector2(200f, 48f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 12f), 22f);
            CreateFlatButton(editPanel, "btnDeleteIntent", "删除意图", new Vector2(170f, 48f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 12f), 22f);
            CreateFlatButton(editPanel, "btnIntentUp", "上移", new Vector2(170f, 48f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(194f, 12f), 22f);
            CreateFlatButton(editPanel, "btnIntentDown", "下移", new Vector2(170f, 48f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(376f, 12f), 22f);

            RectTransform rowTemplate = CreateDesignerRow((RectTransform)editScroll.content);
            rowTemplate.gameObject.SetActive(false);

            RectTransform memberTemplate = CreateDesignerMemberRow((RectTransform)editScroll.content);
            memberTemplate.gameObject.SetActive(false);

            // 初始卡组页：左边全牌池、右边卡组，布局对齐开发者模式的选牌界面
            RectTransform starterPanel = CreatePanel(panel, "goStarterPanel",
                new Color(0.05f, 0.055f, 0.07f), new Vector2(1664f, 640f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -186f));
            starterPanel.gameObject.SetActive(false);

            RectTransform starterPoolPanel = CreatePanel(starterPanel, "goStarterPoolPanel",
                new Color(0.055f, 0.06f, 0.075f), new Vector2(812f, 640f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero);
            RectTransform starterPoolHeader = UiFactory.CreateLabel(starterPoolPanel,
                "txtStarterPoolHeader", "全牌池", 22f, new Color(0.86f, 0.89f, 0.95f),
                new Vector2(760f, 34f), new Vector2(0f, 1f), Vector2.zero,
                TextAlignmentOptions.Left).rectTransform;
            Place(starterPoolHeader, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -10f), new Vector2(760f, 34f));
            CreateScrollArea(starterPoolPanel, "scrollStarterPool", "goStarterPoolContent",
                new Vector2(10f, 10f), new Vector2(-20f, -56f));

            RectTransform starterDeckPanel = CreatePanel(starterPanel, "goStarterDeckPanel",
                new Color(0.055f, 0.06f, 0.075f), new Vector2(812f, 640f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(852f, 0f));
            RectTransform starterDeckHeader = UiFactory.CreateLabel(starterDeckPanel,
                "txtStarterDeckHeader", "初始卡组", 22f, new Color(0.86f, 0.89f, 0.95f),
                new Vector2(760f, 34f), new Vector2(0f, 1f), Vector2.zero,
                TextAlignmentOptions.Left).rectTransform;
            Place(starterDeckHeader, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -10f), new Vector2(760f, 34f));
            CreateScrollArea(starterDeckPanel, "scrollStarterDeck", "goStarterDeckContent",
                new Vector2(10f, 10f), new Vector2(-20f, -56f));

            RectTransform status = UiFactory.CreateLabel(panel, "txtStatus", string.Empty, 20f,
                new Color(0.62f, 0.65f, 0.72f), new Vector2(1000f, 34f),
                new Vector2(0f, 0f), Vector2.zero, TextAlignmentOptions.Left).rectTransform;
            Place(status, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 28f),
                new Vector2(1000f, 34f));

            CreateFlatButton(panel, "btnClose", "关闭", new Vector2(250f, 64f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-300f, 24f), 26f);
            CreateFlatButton(panel, "btnSave", "保存", new Vector2(250f, 64f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 24f), 26f);

            return root;
        }

        /// <summary>左侧列表项：卡图缩略图 + 名字。卡牌/敌人/怪物组合共用。</summary>
        private static Button CreateDesignerListItem(RectTransform parent)
        {
            Button item = CreateFlatButton(parent, "btnItemTemplate", string.Empty,
                new Vector2(380f, 84f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, 20f);

            TextMeshProUGUI caption = item.GetComponentInChildren<TextMeshProUGUI>(true);
            if (caption != null)
            {
                caption.alignment = TextAlignmentOptions.MidlineLeft;
                caption.enableWordWrapping = true;
                caption.overflowMode = TextOverflowModes.Truncate;

                RectTransform captionRect = caption.rectTransform;
                captionRect.anchorMin = Vector2.zero;
                captionRect.anchorMax = Vector2.one;
                captionRect.offsetMin = new Vector2(86f, 6f);
                captionRect.offsetMax = new Vector2(-8f, -6f);
            }

            RectTransform thumb = UiFactory.CreateRect((RectTransform)item.transform, "imgThumb");
            thumb.anchorMin = new Vector2(0f, 0.5f);
            thumb.anchorMax = new Vector2(0f, 0.5f);
            thumb.pivot = new Vector2(0f, 0.5f);
            thumb.anchoredPosition = new Vector2(10f, 0f);
            thumb.sizeDelta = new Vector2(64f, 64f);

            var image = thumb.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.color = new Color(0.18f, 0.20f, 0.24f, 1f);

            return item;
        }

        /// <summary>怪物池成员行：标签 + 敌人下拉框 + 上移/下移/移除。</summary>
        private static RectTransform CreateDesignerMemberRow(RectTransform parent)
        {
            RectTransform row = UiFactory.CreateRect(parent, "goMemberTemplate");
            row.anchorMin = new Vector2(0.5f, 1f);
            row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(1140f, 52f);

            var background = row.gameObject.AddComponent<Image>();
            background.color = new Color(0.06f, 0.065f, 0.08f, 0.85f);
            background.raycastTarget = false;

            RectTransform label = UiFactory.CreateLabel(row, "txtLabel", string.Empty, 21f,
                new Color(0.84f, 0.87f, 0.94f), new Vector2(320f, 40f),
                new Vector2(0f, 1f), Vector2.zero, TextAlignmentOptions.Left).rectTransform;
            Place(label, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -6f),
                new Vector2(320f, 40f));

            TMP_Dropdown dropdown = CreateDropdownField(row, "dropdown", new Vector2(600f, 40f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(340f, -6f));
            if (dropdown != null)
            {
                dropdown.gameObject.SetActive(true);
            }

            CreateFlatButton(row, "btnUp", "上", new Vector2(52f, 40f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(950f, -6f), 18f);
            CreateFlatButton(row, "btnDown", "下", new Vector2(52f, 40f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1006f, -6f), 18f);
            CreateFlatButton(row, "btnRemove", "删", new Vector2(52f, 40f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1062f, -6f), 18f);

            return row;
        }

        /// <summary>属性行模板：标签 + 输入框 + 减/加。运行时按字段类型隐藏加减或设为只读。</summary>
        private static RectTransform CreateDesignerRow(RectTransform parent)
        {
            RectTransform row = UiFactory.CreateRect(parent, "goRowTemplate");
            row.anchorMin = new Vector2(0.5f, 1f);
            row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(1140f, 52f);

            var background = row.gameObject.AddComponent<Image>();
            background.color = new Color(0.06f, 0.065f, 0.08f, 0.85f);
            background.raycastTarget = false;

            RectTransform label = UiFactory.CreateLabel(row, "txtLabel", string.Empty, 21f,
                new Color(0.84f, 0.87f, 0.94f), new Vector2(320f, 40f),
                new Vector2(0f, 1f), Vector2.zero, TextAlignmentOptions.Left).rectTransform;
            Place(label, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -6f),
                new Vector2(320f, 40f));

            CreateInputField(row, "inputField", new Vector2(620f, 40f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(340f, -6f));

            // 枚举字段用真正的下拉框（与输入框同位置，运行时按字段类型二选一显示）
            CreateDropdownField(row, "dropdown", new Vector2(620f, 40f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(340f, -6f));

            CreateFlatButton(row, "btnMinus", "-", new Vector2(52f, 40f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(970f, -6f), 24f);
            CreateFlatButton(row, "btnPlus", "+", new Vector2(52f, 40f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1030f, -6f), 24f);

            return row;
        }

        /// <summary>
        /// 枚举下拉框：直接用 TMP 自带的工厂生成标准结构（Template / Viewport / Content / Item + DropdownItem），
        /// 否则运行时 TMP_Dropdown 找不到它要求的 DropdownItem。生成后只改颜色、字号、尺寸。
        /// </summary>
        private static TMP_Dropdown CreateDropdownField(RectTransform parent, string name, Vector2 size,
            Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            GameObject go = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
            go.name = name;

            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            Place(rect, anchor, pivot, position, size);

            var dropdown = go.GetComponent<TMP_Dropdown>();
            var background = go.GetComponent<Image>();
            if (background != null)
            {
                background.sprite = null;
                background.type = Image.Type.Simple;
                background.color = new Color(0.10f, 0.12f, 0.16f);
            }

            Transform label = go.transform.Find("Label");
            if (label != null)
            {
                var caption = label.GetComponent<TextMeshProUGUI>();
                if (caption != null)
                {
                    caption.fontSize = 21f;
                    caption.color = Color.white;
                    caption.alignment = TextAlignmentOptions.MidlineLeft;
                    caption.enableWordWrapping = false;
                    caption.raycastTarget = false;
                }

                var captionRect = (RectTransform)label;
                captionRect.offsetMin = new Vector2(10f, 4f);
                captionRect.offsetMax = new Vector2(-26f, -4f);
            }

            Transform arrow = go.transform.Find("Arrow");
            if (arrow != null)
            {
                UnityEngine.Object.DestroyImmediate(arrow.gameObject);
            }

            TextMeshProUGUI arrowLabel = UiFactory.CreateLabel(rect, "txtArrow", "v", 18f,
                new Color(0.65f, 0.68f, 0.75f), new Vector2(20f, 20f),
                new Vector2(1f, 0.5f), new Vector2(-14f, 0f));
            arrowLabel.raycastTarget = false;

            Transform template = go.transform.Find("Template");
            if (template != null)
            {
                var templateImage = template.GetComponent<Image>();
                if (templateImage != null)
                {
                    templateImage.sprite = null;
                    templateImage.type = Image.Type.Simple;
                    templateImage.color = new Color(0.07f, 0.08f, 0.10f, 0.98f);
                }

                var scroll = template.GetComponent<ScrollRect>();
                Transform scrollbar = template.Find("Scrollbar");
                if (scrollbar != null)
                {
                    UnityEngine.Object.DestroyImmediate(scrollbar.gameObject);
                }

                if (scroll != null)
                {
                    scroll.verticalScrollbar = null;
                    scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
                }

                // 去掉 Viewport 的 Mask：这套 TMP 模板 + UI/Default 材质下，
                // 蒙版会把整个下拉列表渲染成纯青色。选项很少，不需要裁剪。
                Transform viewport = template.Find("Viewport");
                if (viewport != null)
                {
                    var mask = viewport.GetComponent<Mask>();
                    if (mask != null)
                    {
                        UnityEngine.Object.DestroyImmediate(mask);
                    }

                    var viewportImage = viewport.GetComponent<Image>();
                    if (viewportImage != null)
                    {
                        viewportImage.color = new Color(0f, 0f, 0f, 0f);
                        viewportImage.raycastTarget = true;
                    }
                }

                Transform item = template.Find("Viewport/Content/Item");
                if (item != null)
                {
                    var itemRect = (RectTransform)item;
                    itemRect.sizeDelta = new Vector2(0f, 30f);

                    Transform itemBackground = item.Find("Item Background");
                    if (itemBackground != null)
                    {
                        var image = itemBackground.GetComponent<Image>();
                        if (image != null)
                        {
                            image.sprite = null;
                            image.color = new Color(0.12f, 0.14f, 0.18f);
                        }
                    }

                    Transform checkmark = item.Find("Item Checkmark");
                    if (checkmark != null)
                    {
                        var image = checkmark.GetComponent<Image>();
                        if (image != null)
                        {
                            image.sprite = null;
                            image.color = new Color(0.35f, 0.75f, 0.45f);
                        }

                        ((RectTransform)checkmark).sizeDelta = new Vector2(12f, 12f);
                    }

                    Transform itemLabel = item.Find("Item Label");
                    if (itemLabel != null)
                    {
                        var text = itemLabel.GetComponent<TextMeshProUGUI>();
                        if (text != null)
                        {
                            text.fontSize = 18f;
                            text.color = Color.white;
                            text.raycastTarget = false;
                        }
                    }
                }
            }

            go.SetActive(false);
            return dropdown;
        }

        /// <summary>滚动区（无表头偏移的通用版）：viewport + content + 右侧滚动条。</summary>
        private static ScrollRect CreateScrollArea(RectTransform panel, string scrollName,
            string contentName, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform viewport = UiFactory.CreateRect(panel, scrollName);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = offsetMin;
            viewport.offsetMax = offsetMax;
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = UiFactory.CreateRect(viewport, contentName);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.1f;
            scroll.scrollSensitivity = 40f;

            RectTransform bar = UiFactory.CreateRect(panel, "goScrollbar");
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(1f, 0.5f);
            bar.sizeDelta = new Vector2(8f, -20f);
            bar.anchoredPosition = new Vector2(-8f, 0f);

            var barImage = bar.gameObject.AddComponent<Image>();
            barImage.color = new Color(0.04f, 0.045f, 0.055f, 0.9f);

            RectTransform sliding = UiFactory.CreateRect(bar, "goSlidingArea");
            Stretch(sliding);

            RectTransform handle = UiFactory.CreateRect(sliding, "goHandle");
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            handle.offsetMin = Vector2.zero;
            handle.offsetMax = Vector2.zero;

            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = new Color(0.46f, 0.49f, 0.58f, 0.9f);

            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        /// <summary>输入框：背景 + Text Area（RectMask2D）+ Text + Placeholder，引用全部写进预制体。</summary>
        private static TMP_InputField CreateInputField(RectTransform parent, string name, Vector2 size,
            Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            RectTransform box = UiFactory.CreateBox(parent, name,
                new Color(0.10f, 0.12f, 0.16f), size, anchor, Vector2.zero);
            Place(box, anchor, pivot, position, size);

            var input = box.gameObject.AddComponent<TMP_InputField>();

            RectTransform area = UiFactory.CreateRect(box, "Text Area");
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(10f, 4f);
            area.offsetMax = new Vector2(-10f, -4f);
            area.gameObject.AddComponent<RectMask2D>();

            TextMeshProUGUI text = UiFactory.CreateLabel(area, "Text", string.Empty, 21f,
                Color.white, size, new Vector2(0.5f, 0.5f), Vector2.zero,
                TextAlignmentOptions.MidlineLeft);
            StretchLabel(text);
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.richText = false;

            TextMeshProUGUI placeholder = UiFactory.CreateLabel(area, "Placeholder", "…", 21f,
                new Color(0.45f, 0.48f, 0.55f), size, new Vector2(0.5f, 0.5f), Vector2.zero,
                TextAlignmentOptions.MidlineLeft);
            StretchLabel(placeholder);

            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.targetGraphic = box.GetComponent<Image>();
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.richText = false;
            input.customCaretColor = true;
            input.caretColor = Color.white;
            input.selectionColor = new Color(0.25f, 0.45f, 0.70f, 0.5f);
            return input;
        }

        private static void StretchLabel(TMP_Text text)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------ 公共部件

        /// <summary>按「锚点 + 轴心 + 位置 + 尺寸」摆一个矩形（锚点与轴心相同，位置就是那个角）。</summary>
        private static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static RectTransform CreatePanel(RectTransform parent, string name, Color color,
            Vector2 size, Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            RectTransform panel = UiFactory.CreateBox(parent, name, color, size, anchor, Vector2.zero);
            return Place(panel, anchor, pivot, position, size);
        }

        private static void CreatePanelHeader(RectTransform panel, string name, string text)
        {
            float width = panel.sizeDelta.x - 48f;
            RectTransform label = UiFactory.CreateLabel(panel, name, text, 26f,
                new Color(0.86f, 0.89f, 0.96f), new Vector2(width, 44f),
                new Vector2(0f, 1f), Vector2.zero, TextAlignmentOptions.Left).rectTransform;
            Place(label, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -14f),
                new Vector2(width, 44f));
        }

        /// <summary>面板里的滚动区：viewport（RectMask2D）+ content + 右侧纯色滚动条。</summary>
        private static ScrollRect CreateScrollPanel(RectTransform panel, string scrollName,
            string contentName)
        {
            RectTransform viewport = UiFactory.CreateRect(panel, scrollName);
            viewport.anchorMin = new Vector2(0f, 0f);
            viewport.anchorMax = new Vector2(1f, 1f);
            viewport.offsetMin = new Vector2(18f, 16f);
            viewport.offsetMax = new Vector2(-32f, -64f);
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = UiFactory.CreateRect(viewport, contentName);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.1f;
            scroll.scrollSensitivity = 40f;

            // 滚动条：没有贴图，纯色块；内容不足一屏时 AutoHide 自动收起
            RectTransform bar = UiFactory.CreateRect(panel, "goScrollbar");
            Place(bar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -64f),
                new Vector2(10f, panel.sizeDelta.y - 80f));

            var barImage = bar.gameObject.AddComponent<Image>();
            barImage.color = new Color(0.07f, 0.075f, 0.09f, 0.9f);

            RectTransform sliding = UiFactory.CreateRect(bar, "goSlidingArea");
            Stretch(sliding);

            RectTransform handle = UiFactory.CreateRect(sliding, "goHandle");
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            handle.offsetMin = Vector2.zero;
            handle.offsetMax = Vector2.zero;

            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = new Color(0.46f, 0.49f, 0.58f, 0.9f);

            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        private static Button CreateFlatButton(Transform parent, string name, string caption,
            Vector2 size, Vector2 anchor, Vector2 pivot, Vector2 position, float fontSize)
        {
            RectTransform box = UiFactory.CreateBox(parent, name, new Color(0.16f, 0.20f, 0.28f),
                size, anchor, Vector2.zero);
            Place(box, anchor, pivot, position, size);

            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box.GetComponent<Image>();

            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.22f, 0.28f, 0.38f);
            colors.pressedColor = new Color(0.12f, 0.16f, 0.22f);
            colors.disabledColor = new Color(0.10f, 0.11f, 0.14f, 0.7f);
            button.colors = colors;

            TextMeshProUGUI label = UiFactory.CreateLabel(box, "txtCaption", caption, fontSize,
                Color.white, size, new Vector2(0.5f, 0.5f), Vector2.zero);
            label.raycastTarget = false;
            return button;
        }

        /// <summary>
        /// 读取 UI 美术贴图。导入参数（Point、无压缩、PPU=100/3、九宫格边）
        /// 已经写在 png 的 .meta 里，这里只负责按路径取 Sprite。
        /// </summary>
        private static Sprite LoadUiSprite(string file)
        {
            string path = "Assets/Game/Art/UI/buttons/" + file + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogError("[流程预制体] 找不到 UI 贴图 " + path);
            }

            return sprite;
        }

        private static GameObject CreateRoot(string name, Color background)
        {
            var root = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(1920f, 1080f);

            var image = root.AddComponent<Image>();
            image.color = background;
            image.raycastTarget = true;
            return root;
        }

        /// <summary>按钮模板：布局组里的一块，运行时克隆它来加按钮。文字节点名固定为 txtCaption。</summary>
        private static RectTransform CreateButtonTemplate(RectTransform parent, float width, float height,
            float fontSize)
        {
            RectTransform box = UiFactory.CreateBox(parent, "btnTemplate",
                new Color(0.16f, 0.20f, 0.28f), new Vector2(width, height),
                new Vector2(0.5f, 0.5f), Vector2.zero);

            var element = box.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.preferredHeight = height;

            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box.GetComponent<Image>();

            UiFactory.CreateLabel(box, "txtCaption", string.Empty, fontSize, Color.white,
                new Vector2(width - 20f, height - 8f), new Vector2(0.5f, 0.5f), Vector2.zero);

            return box;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>一条绑定：变量名 + 组件类型（null 表示 GameObject）+ 节点名（为空表示根节点）。</summary>
        private readonly struct Bind
        {
            public Bind(string name, Type type, string node = null)
            {
                Name = name;
                Type = type;
                Node = node;
            }

            public string Name { get; }
            public Type Type { get; }
            public string Node { get; }
        }

        /// <summary>生成绑定脚本所需的快照（预制体卸载后不能再碰 mono）。</summary>
        private sealed class PrefabOutput
        {
            public string ClassName;
            public int Expected;
            public int HashCode;
            public List<string> Names;
            public List<string> TypeNames;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
