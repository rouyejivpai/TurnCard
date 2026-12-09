using System.Text;
using TurnCard.Game.Data;
using TurnCard.Game.Run;
using UnityEditor;
using UnityEngine;

namespace TurnCard.EditorTools
{
    /// <summary>
    /// 幕 / 场刷新规则的离线自检（纯逻辑，不进战斗）。
    ///
    /// 规则：一幕 6 场 —— 场 1~3 只刷普通 / 精英（三张候选：至少 1 普通 + 至少 1 精英），
    /// 场 4 商店、场 5 火堆、场 6 首领；一局 3 幕，第 3 幕首领打完通关。
    ///
    /// 用 <c>Tools/TurnCard/检查幕场规则</c> 跑；改规则后先跑它，再进游戏手测。
    /// </summary>
    public static class ActRuleCheck
    {
        [MenuItem("Tools/TurnCard/检查幕场规则", priority = 221)]
        public static void RunFromMenu()
        {
            Debug.Log(Run());
        }

        public static string Run()
        {
            if (EditorApplication.isPlaying)
            {
                return "[幕场检查] 请在非运行状态下执行（它会把当前局换成自检用的新局）";
            }

            var content = Resources.Load<BattleContent>("BattleContent");
            if (content == null)
            {
                return "[幕场检查] 找不到 BattleContent，先跑一次数据表导入";
            }

            var log = new StringBuilder();
            log.AppendLine("[幕场检查] 内容：" + content.Cards.Length + " 张卡 / " +
                           content.Enemies.Length + " 个敌人 / " +
                           content.Encounters.Length + " 条遭遇");

            // 自检用新局；跑完把原来的存回去，避免顺手把开发者正在调的一局冲掉
            RunSaveData backup = RunState.HasRun ? RunState.Current.ExportSave() : null;

            int errors = 0;
            int floorsChecked = 0;
            RunState run = RunState.NewRun();

            try
            {
                if (run.ActFloorText != "第一幕 · 第 1 场")
                {
                    errors++;
                    log.AppendLine("  [错] 初始文案应为「第一幕 · 第 1 场」，实际「" +
                                   run.ActFloorText + "」");
                }

                for (int act = 1; act <= RunState.ActCount; act++)
                {
                    for (int floor = 1; floor <= RunState.FloorsPerAct; floor++)
                    {
                        floorsChecked++;
                        string where = "第" + act + "幕 第" + floor + "场";

                        if (run.Act != act || run.Floor != floor)
                        {
                            errors++;
                            log.AppendLine("  [错] " + where + "：进度应为 " + act + "/" + floor +
                                           "，实际 " + run.Act + "/" + run.Floor);
                        }

                        run.RollRouteOptions(content);
                        errors += CheckOptions(run, where, log);

                        // 模拟「打第一张」；首领场前先掉点血，用来验证幕间回血
                        if (floor == RunState.BossFloor)
                        {
                            run.TakeDamage(10);
                        }

                        MapNode node = run.ChooseRoute(0);
                        if (node == null)
                        {
                            errors++;
                            log.AppendLine("  [错] " + where + "：ChooseRoute(0) 返回 null");
                            break;
                        }

                        if (floor == RunState.BossFloor)
                        {
                            int before = run.Hp;
                            bool finished = run.SettleNode(30);
                            bool lastAct = act >= RunState.ActCount;

                            if (lastAct)
                            {
                                if (!finished || !run.IsVictory)
                                {
                                    errors++;
                                    log.AppendLine("  [错] " + where + "：第 3 幕首领打完应通关，" +
                                                   "实际 finished=" + finished +
                                                   " IsVictory=" + run.IsVictory);
                                }
                            }
                            else
                            {
                                if (finished)
                                {
                                    errors++;
                                    log.AppendLine("  [错] " + where + "：非最后一幕不应通关");
                                }

                                if (run.Act != act + 1 || run.Floor != 1)
                                {
                                    errors++;
                                    log.AppendLine("  [错] " + where + "：应进入第 " + (act + 1) +
                                                   " 幕第 1 场，实际 " + run.Act + "/" + run.Floor);
                                }

                                int expectHeal = run.MaxHp * 30 / 100;
                                int expectHp = Mathf.Min(run.MaxHp, before + expectHeal);
                                if (run.Hp != expectHp)
                                {
                                    errors++;
                                    log.AppendLine("  [错] " + where + "：幕间回血应为 " +
                                                   before + "→" + expectHp + "，实际 " + run.Hp);
                                }
                            }
                        }
                        else
                        {
                            bool finished = run.SettleNode(30);
                            if (finished)
                            {
                                errors++;
                                log.AppendLine("  [错] " + where + "：不该在首领前通关");
                            }

                            if (run.Floor != floor + 1 || run.Act != act)
                            {
                                errors++;
                                log.AppendLine("  [错] " + where + "：应推进到第 " + (floor + 1) +
                                               " 场，实际 " + run.Act + "/" + run.Floor);
                            }
                        }
                    }
                }

                errors += CheckSaveRoundTrip(run, log);
            }
            finally
            {
                if (backup != null)
                {
                    RunState.Restore(backup);
                    EncounterDraw.ResetAll();
                }
                else
                {
                    // 自检会换掉内存里的当前局，跑完丢掉，别让开发者接着用一个假的进度
                    RunState.ClearCurrent();
                }
            }

            log.AppendLine("检查场次=" + floorsChecked + "  错误=" + errors);
            log.AppendLine(errors == 0 ? "== 幕 / 场规则正确 ==" : "== 有错误，见上面逐条 ==");
            return log.ToString();
        }

        private static int CheckOptions(RunState run, string where, StringBuilder log)
        {
            int errors = 0;
            int count = run.RouteOptions.Count;

            if (run.Floor <= RunState.BattleFloorsPerAct)
            {
                if (count != 3)
                {
                    errors++;
                    log.AppendLine("  [错] " + where + "：候选应为 3 张，实际 " + count);
                }

                int normal = 0;
                int elite = 0;
                for (int i = 0; i < count; i++)
                {
                    MapNode node = run.RouteOptions[i];
                    if (node.Type == MapNodeType.Battle)
                    {
                        normal++;
                    }
                    else if (node.Type == MapNodeType.Elite)
                    {
                        elite++;
                    }
                    else
                    {
                        errors++;
                        log.AppendLine("  [错] " + where + "：出现非战斗候选 " + node.Type);
                    }

                    if (!node.HasEncounter)
                    {
                        errors++;
                        log.AppendLine("  [错] " + where + "：候选「" + node.Label + "」没有抽到遭遇");
                    }
                }

                if (normal < 1 || elite < 1)
                {
                    errors++;
                    log.AppendLine("  [错] " + where + "：应至少 1 普通 + 1 精英，实际 普通 " +
                                   normal + " / 精英 " + elite);
                }
            }
            else
            {
                MapNodeType expect = RunState.FixedTypeForFloor(run.Floor);
                if (count != 1)
                {
                    errors++;
                    log.AppendLine("  [错] " + where + "：应是唯一节点，实际 " + count + " 个候选");
                }
                else if (run.RouteOptions[0].Type != expect)
                {
                    errors++;
                    log.AppendLine("  [错] " + where + "：应为 " + expect + "，实际 " +
                                   run.RouteOptions[0].Type);
                }
            }

            return errors;
        }

        private static int CheckSaveRoundTrip(RunState run, StringBuilder log)
        {
            int errors = 0;
            RunSaveData data = run.ExportSave();
            if (data.Act != run.Act || data.Floor != run.Floor)
            {
                errors++;
                log.AppendLine("  [错] 存档里的幕/场与状态不一致");
            }

            RunState restored = RunState.Restore(data);
            if (restored.Act != run.Act || restored.Floor != run.Floor)
            {
                errors++;
                log.AppendLine("  [错] 读档后幕/场丢了：应为 " + run.Act + "/" + run.Floor +
                               "，实际 " + restored.Act + "/" + restored.Floor);
            }

            return errors;
        }
    }
}
