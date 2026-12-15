using System.Reflection;

using BveTypes.ClassWrappers;

namespace Urbalis888.Display
{
    /// <summary>
    /// 给动态创建的 <see cref="Needle"/> 注入 BVE 内部的指针物理求解器。
    /// </summary>
    /// <remarks>
    /// 移植自 JREMonitors 的 <c>NeedlePhysicsHelper</c>（MIT）。
    /// BVE 从 Panel 文件解析指针时会一并创建物理求解器（<c>cb</c> 的 <c>a</c> 字段，类型 <c>u</c>）；
    /// 用 <c>new Needle(timeManager)</c> 直接构造时该字段为 null，
    /// BVE 每帧在 <c>cb.a(object, EventArgs)</c> 里访问它就会抛 <see cref="System.NullReferenceException"/>。
    /// </remarks>
    internal static class NeedlePhysics
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly FieldInfo SolverField = typeof(cb).GetField("a", Flags);

        /// <summary>
        /// 若指针还没有物理求解器，则创建一个挂上去。
        /// </summary>
        /// <returns>注入后指针是否可用。</returns>
        public static bool Inject(Needle needle, Scenario scenario)
        {
            if (needle == null || scenario == null) return false;
            if (!(needle.Src is cb needleSource))
            {
                PluginLog.Write("NeedlePhysics: Needle.Src 不是 cb，跳过");
                return true;
            }

            if (SolverField == null)
            {
                PluginLog.Write("NeedlePhysics: 找不到 cb.a 字段，跳过");
                return true;
            }

            if (SolverField.GetValue(needleSource) != null) return true;
            if (!(scenario.TimeManager?.Src is cn timeManagerSource))
            {
                PluginLog.Write("NeedlePhysics: TimeManager.Src 不是 cn，无法注入");
                return false;
            }

            var solver = new u(timeManagerSource);
            SolverField.SetValue(needleSource, solver);
            PluginLog.Write("NeedlePhysics: 已注入指针物理求解器");
            return true;
        }
    }
}
