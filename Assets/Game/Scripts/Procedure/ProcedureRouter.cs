using System;
using GameFramework.Fsm;
using GameFramework.Procedure;

namespace TurnCard.Game.Procedure
{
    /// <summary>
    /// 流程路由：让「不属于任何流程」的代码（比如设置界面）也能请求切流程。
    ///
    /// GameFramework 的 ChangeState 是 <c>FsmState</c> 上的受保护方法，外部拿不到，
    /// 所以每个流程进入时把自己的切法注册进来，最后进入的那个生效。
    /// </summary>
    public static class ProcedureRouter
    {
        private static Action s_ReturnToMainMenu;

        /// <summary>流程进入时调用，登记「回主菜单」的切法。</summary>
        public static void RegisterReturnToMainMenu(IFsm<IProcedureManager> owner,
            Action<IFsm<IProcedureManager>> changeState)
        {
            if (owner == null || changeState == null)
            {
                return;
            }

            s_ReturnToMainMenu = () => changeState(owner);
        }

        /// <summary>回到主菜单；没有可用路由时返回 false。</summary>
        public static bool ReturnToMainMenu()
        {
            Action action = s_ReturnToMainMenu;
            if (action == null)
            {
                return false;
            }

            action();
            return true;
        }
    }
}
