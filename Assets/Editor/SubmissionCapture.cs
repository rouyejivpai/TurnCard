using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TurnCard.Game.Data;
using TurnCard.Game.Run;
using TurnCard.Game.UI;
using UnityEditor;
using UnityEngine;
using Window.BattleForm;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 一键抓取「21天游戏开发挑战」提交用的图集原图（v2）。
    ///
    /// 用法：先进入 Play 模式（主菜单停住即可），再执行
    ///   Tools/TurnCard/提交素材/抓取截图
    /// 原图写到 Submission/_raw/（不进 git），随后由
    /// Tools/ArtPipeline/submission/prep_gallery.py 出成品并做体积/比例校验。
    ///
    /// v2 相对 v1 的改动：
    /// - 每张图拍之前先断言「该在的东西真的在」（舞台道具 / 界面窗口），把结果打进 Console；
    ///   不然截图可能是关着的幕布，而这条流水线里没有人眼可以复核。
    /// - 主菜单的「开发者模式」按钮在拍封面之前就藏掉。
    /// - 补卡牌图鉴一张（展示卡面美术密度）。
    /// </summary>
    public static class SubmissionCapture
    {
        public const string OutDir = "Submission/_raw";

        [MenuItem("Tools/TurnCard/提交素材/抓取截图")]
        public static void StartCapture()
        {
            if (!Application.isPlaying)
            {
                Debug.LogError("[SubmissionCapture] 请先进入 Play 模式（主菜单停住即可）再执行。");
                return;
            }

            var go = new GameObject("[SubmissionCapture]");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<SubmissionCaptureRunner>();
        }
    }

    public class SubmissionCaptureRunner : MonoBehaviour
    {
        private const BindingFlags AnyInstance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<string> m_Written = new List<string>();
        private readonly List<string> m_Problems = new List<string>();

        private IEnumerator Start()
        {
            Directory.CreateDirectory(SubmissionCapture.OutDir);
            Debug.Log("[SubmissionCapture] 开始抓图…");

            yield return new WaitForSecondsRealtime(2.0f);

            // 开发者模式不属于对外展示内容，拍封面之前就藏掉
            HideIfExists("FormHost/MenuScreenWindow(Clone)/goButtons/Btn_开发者模式");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("r01_title", "菜单标题（已隐藏开发者模式）");

            // ---- 卡牌图鉴：直接复用牌堆陈列界面 ----
            yield return CaptureCodex();
            yield return Shot("r02_codex", "卡牌图鉴");

            CloseTopScreen();
            yield return new WaitForSecondsRealtime(1.0f);

            // ---- 打开战斗界面，藏掉主菜单 ----
            TurnCard.Game.UIHost.Shared.Open<BattleForm>("UI/Battle/BattleFormWindow");
            yield return new WaitForSecondsRealtime(3.0f);
            HideIfExists("FormHost/MenuScreenWindow(Clone)");

            BattleForm form = Object.FindObjectOfType<BattleForm>();
            if (form == null)
            {
                m_Problems.Add("拿不到 BattleForm，后续全部跳过");
                Finish();
                yield break;
            }

            // ---- 选关：第一幕第一场，3 张候选 ----
            RunState.Current.DebugSetProgress(1, 1);
            form.EnterRouteSelect();
            yield return new WaitForSecondsRealtime(3.0f);
            yield return Shot("r03_route", "选关（3 张候选）");

            // ---- 战斗：双精英 ----
            form.DebugRestartWith(Lineup(8, 9));
            yield return new WaitForSecondsRealtime(4.0f);
            form.DebugReplaceHand(new[] { 1, 3, 20, 7, 2 });
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("r04_battle_elite", "双精英战斗");

            // ---- 战斗：首领 ----
            form.DebugRestartWith(Lineup(22));
            yield return new WaitForSecondsRealtime(4.0f);
            form.DebugReplaceHand(new[] { 38, 23, 9, 12, 36 });
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("r05_battle_boss", "首领战斗（麦克白）");

            // ---- 商店 ----
            RunState.Current.DebugSetProgress(1, 4);
            form.EnterRouteSelect();
            yield return new WaitForSecondsRealtime(2.0f);
            Invoke(form, "OnRoutePicked", 0);
            yield return new WaitForSecondsRealtime(7.0f);
            yield return Shot("r06_shop", "商店", "StageMerchant");

            // ---- 火堆 ----
            RunState.Current.DebugSetProgress(1, 5);
            form.EnterRouteSelect();
            yield return new WaitForSecondsRealtime(2.0f);
            Invoke(form, "OnRoutePicked", 0);
            yield return new WaitForSecondsRealtime(7.0f);
            yield return Shot("r07_rest", "火堆", "StageCampfire");

            // ---- 胜利后的三选一奖励 ----
            RunState.Current.DebugSetProgress(1, 1);
            form.DebugRestartWith(Lineup(1));
            yield return new WaitForSecondsRealtime(4.0f);
            form.DebugReplaceHand(new[] { 1, 3, 7, 20 });
            yield return new WaitForSecondsRealtime(1.5f);
            form.DebugKillAll();
            yield return new WaitForSecondsRealtime(8.0f);
            yield return Shot("r08_reward", "胜利奖励选牌");

            // ---- 通关结算 ----
            Invoke(form, "ShowResult", true, "通关");
            yield return new WaitForSecondsRealtime(3.5f);
            yield return Shot("r09_victory", "通关结算");

            Finish();
        }

        // ---------------- 卡牌图鉴 ----------------

        private IEnumerator CaptureCodex()
        {
            yield return new WaitForEndOfFrame();

            CardListViewScreen screen = null;
            try
            {
                screen = TurnCard.Game.UIHost.Shared.Open<CardListViewScreen>(CardListViewScreen.ResourcePath);
            }
            catch (System.Exception e)
            {
                m_Problems.Add("图鉴打不开：" + e.Message);
            }

            if (screen == null)
            {
                m_Problems.Add("图鉴返回 null");
                yield break;
            }

            var content = Resources.Load<BattleContent>("BattleContent");
            var cards = new List<CardDefinition>();
            if (content != null && content.Cards != null)
            {
                foreach (CardDefinition card in content.Cards)
                {
                    if (card != null)
                    {
                        cards.Add(card);
                    }
                }
            }

            cards.Sort((a, b) => a.Id.CompareTo(b.Id));

            try
            {
                screen.SetHeader("卡牌图鉴", "共 " + cards.Count + " 张");
                screen.ShowCards(cards, null);
            }
            catch (System.Exception e)
            {
                m_Problems.Add("图鉴填充失败：" + e.Message);
            }

            yield return new WaitForSecondsRealtime(2.0f);
        }

        // ---------------- 基础工具 ----------------

        private IEnumerator Shot(string name, string what, params string[] expectObjects)
        {
            yield return new WaitForEndOfFrame();

            int w = Screen.width;
            int h = Screen.height;

            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex == null)
            {
                m_Problems.Add(name + " 截图为空");
                yield break;
            }

            string path = Path.Combine(SubmissionCapture.OutDir, name + ".png");
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(tex));
            Object.Destroy(tex);
            m_Written.Add(path);

            // 断言：期望的物体是否真的在场景里
            var missing = new List<string>();
            foreach (string expect in expectObjects)
            {
                if (!ExistsByNameContains(expect))
                {
                    missing.Add(expect);
                }
            }

            string verify = missing.Count == 0
                ? "OK"
                : "MISSING(" + string.Join(",", missing.ToArray()) + ")";
            if (missing.Count > 0)
            {
                m_Problems.Add(name + " 缺少 " + string.Join(",", missing.ToArray()));
            }

            Debug.Log("[SubmissionCapture] " + name + " | " + what + " | " + verify
                + " | " + w + "x" + h);
        }

        private static bool ExistsByNameContains(string token)
        {
            var all = Object.FindObjectsOfType<Transform>(true);
            foreach (Transform t in all)
            {
                if (t == null || !t.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (t.name.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static void HideIfExists(string path)
        {
            var go = GameObject.Find(path);
            if (go != null)
            {
                go.SetActive(false);
            }
        }

        private static void CloseTopScreen()
        {
            var screen = Object.FindObjectOfType<CardListViewScreen>();
            if (screen == null)
            {
                return;
            }

            var form = screen.GetComponent<UnityGameFramework.Runtime.UIForm>();
            if (form != null)
            {
                TurnCard.Game.UIHost.Shared.Close(form);
            }
        }

        private static EnemyDefinition[] Lineup(params int[] ids)
        {
            var content = Resources.Load<BattleContent>("BattleContent");
            var list = new List<EnemyDefinition>();
            if (content == null || content.Enemies == null)
            {
                return list.ToArray();
            }

            foreach (int id in ids)
            {
                foreach (EnemyDefinition e in content.Enemies)
                {
                    if (e != null && e.Id == id)
                    {
                        list.Add(e);
                        break;
                    }
                }
            }

            return list.ToArray();
        }

        private static void Invoke(object target, string method, params object[] args)
        {
            if (target == null)
            {
                return;
            }

            MethodInfo m = target.GetType().GetMethod(method, AnyInstance);
            if (m == null)
            {
                Debug.LogError("[SubmissionCapture] 找不到方法 " + method);
                return;
            }

            m.Invoke(target, args);
        }

        private void Finish()
        {
            Debug.Log("[SubmissionCapture] 完成：写出 " + m_Written.Count + " 张，问题 "
                + m_Problems.Count + " 条\n" + string.Join("\n", m_Written.ToArray())
                + (m_Problems.Count > 0 ? "\n问题：\n" + string.Join("\n", m_Problems.ToArray()) : string.Empty));
            Destroy(gameObject);
        }
    }
}
