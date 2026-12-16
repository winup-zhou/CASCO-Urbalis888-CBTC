using System;

using BveEx.Extensions.Native;
using BveEx.Extensions.SoundFactory;
using BveEx.PluginHost;
using BveEx.PluginHost.Plugins;

namespace Urbalis888
{
    /// <summary>
    /// CASCO Urbalis 888 CBTC 车辆插件的 BveEX 入口。
    /// </summary>
    /// <remarks>
    /// 迁移前本插件是以 DllExport 导出 ATS プラグイン ABI 的「传统 ATS 插件」，
    /// 由 BVE 按车辆文件里的 <c>AtsPlugin</c> 项直接加载。
    /// 迁移到 BveEX 后改为车辆插件（<see cref="PluginType.VehiclePlugin"/>），
    /// 由 <c>{VehicleName}.VehiclePluginUsing.xml</c> 引用本 DLL 后由 BveEX 加载，
    /// 原先的 Load / Elapse / KeyDown 等回调改由 <see cref="INative"/> 的事件与
    /// <see cref="Tick"/> 承担。
    /// </remarks>
    [Plugin(PluginType.VehiclePlugin)]
    public sealed class PluginMain : AssemblyPluginBase
    {
        /// <summary>
        /// 传统 ATS プラグイン互換機能。面板/声音数组、车辆状态、按键与各类事件都从这里取得。
        /// </summary>
        internal INative NativeExtension { get; }

        /// <summary>
        /// 对 BVE 本体内部的访问入口（主窗体、Scenario 等）。
        /// </summary>
        internal IBveHacker Hacker => BveHacker;

        /// <summary>BveEX 插件集合（用于查找轨旁 map 插件）。</summary>
        internal IPluginSet PluginSet => Plugins;

        internal ISoundFactory SoundFactory => Extensions.GetExtension<ISoundFactory>();

        public PluginMain(PluginBuilder builder) : base(builder)
        {
            NativeExtension = Extensions.GetExtension<INative>();
            Urbalis888Ats.Load(this);
        }

        public override void Tick(TimeSpan elapsed)
        {
            try
            {
                Urbalis888Ats.OnTick(elapsed);
            }
            catch (Exception ex)
            {
                Urbalis888Ats.Log("Tick exception: " + ex);
            }
        }

        public override void Dispose()
        {
            Urbalis888Ats.DisposePlugin();
        }
    }
}
