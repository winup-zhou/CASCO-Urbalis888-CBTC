using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

using BveEx.Extensions.SoundFactory;
using BveTypes.ClassWrappers;

using BveSound = BveTypes.ClassWrappers.Sound;

namespace Urbalis888
{
    /// <summary>
    /// DMI 提示音播放（BVE 原生音频引擎）。
    /// 不同提示音使用独立 Sound，可以叠加播放；同一提示音再次触发时先停止旧实例再从头播放。
    /// 警告音在满足条件时循环，条件消失时立即停止。
    /// </summary>
    internal static class SoundManager
    {
        private const string SoundFolder = "Sounds";

        private sealed class LoadedSound
        {
            public BveSound Sound;
            public double DurationMs;
            public bool Active;
            public int StartTick;
        }

        private static readonly string[] Names =
        {
            "eb", "warning", "ack_message", "target",
            "high_message", "low_message", "departure", "default",
        };

        private static readonly Dictionary<string, LoadedSound> Loaded = new Dictionary<string, LoadedSound>();
        private static double VolumeScale
        {
            get
            {
                var percent = Math.Max(0.0, Math.Min(100.0, UrbalisState.Volume));
                return Math.Max(0.0, Math.Min(1.0, percent / 100.0));
            }
        }
        private static ISoundFactory factory;
        private static bool warningActive;
        private static bool initialized;
        private static bool disposed;
        private static bool statePrimed;
        private static int nextLoadAttempt;
        private static bool loggedUnavailable;

        // 事件边沿检测状态
        private static bool lastEbActive;
        private static bool lastWarning;
        private static bool lastBmPrompt;
        private static bool lastTargetShown;
        private static double lastTargetSpeed = double.NaN;
        private static bool lastDepartureAllowed;
        private static int lastMessageCount;

        public static void Initialize()
        {
            // BVE 在不重启进程的情况下重新加载场景时，会销毁并重新创建插件实例
            // （触发 DisposePlugin），但静态字段仍然保留。因此 Initialize 必须能在
            // 上一次 Dispose 之后重新启用，否则重载后所有 DMI 提示音都会被 disposed
            // 短路而静音。首次初始化与重载都走同一路径。
            var reinitializing = disposed || initialized;
            disposed = false;
            initialized = true;
            ResetScenarioState();
            if (reinitializing)
            {
                PluginLog.Write("SoundManager: 场景重载后重新初始化");
            }
        }

        public static void ResetScenarioState()
        {
            ReleaseSounds();
            warningActive = false;
            nextLoadAttempt = 0;
            loggedUnavailable = false;

            lastEbActive = false;
            lastWarning = false;
            lastBmPrompt = false;
            lastTargetShown = false;
            lastTargetSpeed = double.NaN;
            lastDepartureAllowed = false;
            lastMessageCount = 0;
            statePrimed = false;
        }

        /// <summary>
        /// ATC 重启/旁路离线期间：停止当前所有提示音（尤其 EB/警告循环）并同步边沿状态，
        /// 避免恢复时补播旧状态的提示音；旁路期间移动时的红针/红方块由 DMI 直接绘制，不发声。
        /// </summary>
        public static void SilenceForOffline()
        {
            if (!initialized || disposed) return;
            SetWarning(false);
            foreach (var pair in Loaded)
            {
                var item = pair.Value;
                if (item == null) continue;
                try { item.Sound?.Stop(0); } catch { }
                item.Active = false;
            }
            statePrimed = true;
            lastEbActive = true;
            lastWarning = false;
            lastBmPrompt = Urbalis888Ats.BMsel;
            lastTargetShown = false;
            lastTargetSpeed = double.NaN;
            lastDepartureAllowed = false;
            lastMessageCount = Urbalis888Ats.Messages?.Count ?? 0;
        }

        /// <summary>播放一次；若同一音效还在播放，先停止并从头重播。</summary>
        private static void Play(string name)
        {
            if (!EnsureLoaded() || !Loaded.TryGetValue(name, out var loaded)) return;

            try
            {
                loaded.Sound.Stop(0);
                loaded.Sound.Play(VolumeScale, 1.0, 0);
                loaded.Active = true;
                loaded.StartTick = Environment.TickCount;
            }
            catch (Exception ex)
            {
                loaded.Active = false;
                PluginLog.Write("Sound play exception: " + name + " : " + ex.Message);
            }
        }

        /// <summary>调整音量时的短促确认音（默认约 200ms）。</summary>
        public static void PlayVolumeFeedback()
        {
            if (!initialized || disposed) return;
            Play("default");
        }

        private static void SetWarning(bool active)
        {
            warningActive = active;
            if (!active)
            {
                // 警告条件消失时立即停止，不等当前循环片段播放完
                if (Loaded.TryGetValue("warning", out var loaded))
                {
                    try { loaded.Sound.Stop(0); } catch { }
                    loaded.Active = false;
                }
            }
        }

        public static void Update(bool manualEbApplied, bool suppressEbSound = false)
        {
            if (!initialized || disposed) return;
            EnsureLoaded();

            if (!statePrimed)
            {
                // 场景开始时已存在的状态不触发提示音（例如 E217 初始制动手柄在紧急位）
                statePrimed = true;
                lastEbActive = Urbalis888Ats.ebState != EbState.None || manualEbApplied;
                lastWarning = UrbalisState.EbLevel == EbLevelState.Warning;
                SetWarning(lastWarning);
                lastBmPrompt = Urbalis888Ats.BMsel;
                lastTargetShown = UrbalisState.ShowTargetInfo;
                lastTargetSpeed = lastTargetShown
                    ? (Urbalis888Ats.nextLimit?.Limit ?? double.NaN)
                    : double.NaN;
                // 场景开始时消息列表已清空；首帧新增的低/高优先级消息仍需触发提示音。
                lastMessageCount = 0;
                lastDepartureAllowed = UrbalisState.DepartureIndication == DepartureIndicationState.Allowed;
                TickChannels();
                return;
            }

            // 紧急制动施加：ATC 自动触发或手动紧急制动（含零速时）都播放一次 s_eb
            var ebActive = Urbalis888Ats.ebState != EbState.None || manualEbApplied;
            // ATB 到达/激活瞬态的紧急制动是系统状态显示，不播放 EB 提示音。
            if (ebActive && !lastEbActive && !suppressEbSound) Play("eb");
            lastEbActive = ebActive;

            // 接近紧急制动干预速度告警：条件满足时循环，条件消失立即停止
            var warning = UrbalisState.EbLevel == EbLevelState.Warning;
            if (warning != lastWarning) SetWarning(warning);
            lastWarning = warning;

            // 按下 BM 按钮出现“强制/非强制”选择提示：播放一次 s_ack_message
            var bmPrompt = Urbalis888Ats.BMsel;
            if (bmPrompt && !lastBmPrompt) Play("ack_message");
            lastBmPrompt = bmPrompt;

            // 目标速度变化时播放一次 s_target；仅目标距离变化而目标速度不变时不重复播放
            var targetShown = UrbalisState.ShowTargetInfo;
            var targetSpeed = Urbalis888Ats.nextLimit?.Limit ?? double.NaN;
            // 目标速度消失/目标不显示时不能触发提示音；仅在目标有效显示且速度变化时播放。
            var targetSpeedValid = targetShown && !double.IsNaN(targetSpeed) && targetSpeed >= 0;
            var targetSpeedChanged = targetSpeedValid
                                     && (double.IsNaN(lastTargetSpeed)
                                         || Math.Abs(targetSpeed - lastTargetSpeed) > 0.5);
            // 目标消失的那一帧不响；消失后重新出现（即使速度相同）应再次播放。
            if (targetSpeedValid && (!lastTargetShown || targetSpeedChanged)) Play("target");
            lastTargetShown = targetSpeedValid;
            if (targetSpeedValid) lastTargetSpeed = targetSpeed;

            // 新消息：优先级 2 为高优先级，优先级 1 为低优先级
            var messages = Urbalis888Ats.Messages;
            var count = messages?.Count ?? 0;
            if (count > lastMessageCount && messages != null && count > 0)
            {
                var priority = messages[count - 1].Item3;
                if (priority == 2) Play("high_message");
                else if (priority == 1) Play("low_message");
            }
            lastMessageCount = count;

            // 允许发车：播放一次 s_departure
            var departureAllowed = UrbalisState.DepartureIndication == DepartureIndicationState.Allowed;
            if (departureAllowed && !lastDepartureAllowed) Play("departure");
            lastDepartureAllowed = departureAllowed;

            TickChannels();
        }

        private static void TickChannels()
        {
            if (!EnsureLoaded()) return;

            foreach (var pair in Loaded)
            {
                if (pair.Key == "warning") continue;
                var channel = pair.Value;
                if (!channel.Active) continue;
                var elapsed = unchecked(Environment.TickCount - channel.StartTick);
                if (elapsed >= channel.DurationMs + 30) channel.Active = false;
            }

            if (!Loaded.TryGetValue("warning", out var warning))
            {
                return;
            }

            if (!warningActive)
            {
                if (warning.Active)
                {
                    try { warning.Sound.Stop(0); } catch { }
                    warning.Active = false;
                }
                return;
            }

            var warningElapsed = unchecked(Environment.TickCount - warning.StartTick);
            if (!warning.Active || warningElapsed >= warning.DurationMs + 30)
            {
                try
                {
                    warning.Sound.Stop(0);
                    warning.Sound.Play(VolumeScale, 1.0, 0);
                    warning.Active = true;
                    warning.StartTick = Environment.TickCount;
                }
                catch (Exception ex)
                {
                    warning.Active = false;
                    PluginLog.Write("Warning loop exception: " + ex.Message);
                }
            }
        }

        private static bool EnsureLoaded()
        {
            if (Loaded.Count > 0) return true;
            if (Environment.TickCount < nextLoadAttempt) return false;
            nextLoadAttempt = unchecked(Environment.TickCount + 1000);

            try
            {
                factory = Urbalis888Ats.Plugin?.SoundFactory;
                if (factory == null || !factory.IsAvailable)
                {
                    if (!loggedUnavailable)
                    {
                        loggedUnavailable = true;
                        PluginLog.Write("SoundFactory unavailable");
                    }
                    return false;
                }

                foreach (var name in Names)
                {
                    var path = Path.Combine(Config.PluginDir, SoundFolder, "s_" + name + ".wav");
                    if (!File.Exists(path))
                    {
                        PluginLog.Write("Sound missing: " + path);
                        continue;
                    }

                    try
                    {
                        var sound = factory.LoadFrom(path, 1.0, BveSound.SoundPosition.Cab, 1);
                        if (sound == null)
                        {
                            PluginLog.Write("Sound load failed: " + path);
                            continue;
                        }
                        Loaded[name] = new LoadedSound
                        {
                            Sound = sound,
                            DurationMs = ReadWavDurationMs(path),
                        };
                    }
                    catch (Exception ex)
                    {
                        PluginLog.Write("Sound load exception: " + path + " : " + ex.Message);
                    }
                }

                if (Loaded.Count > 0)
                {
                    PluginLog.Write("SoundFactory loaded: " + Loaded.Count + " sounds");
                    return true;
                }
            }
            catch (Exception ex)
            {
                PluginLog.Write("SoundFactory exception: " + ex.Message);
            }
            return false;
        }

        private static void ReleaseSounds()
        {
            foreach (var item in Loaded.Values)
            {
                try { item.Sound?.Stop(0); } catch { }
                DetachBveSoundHandler(item.Sound);
                try { item.Sound?.Dispose(); } catch { }
                item.Active = false;
            }
            Loaded.Clear();
        }

        /// <summary>
        /// BVE 的 Sound.Dispose 只退订时间管理器的一个事件，另一个时间跳转事件仍保留处理器，
        /// F8 快进等操作会调用到已释放对象并抛 NullReferenceException。这里在释放前手动退订。
        /// </summary>
        private static void DetachBveSoundHandler(BveSound sound)
        {
            if (sound == null) return;
            try
            {
                var src = sound.Src;
                if (src == null) return;

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var timeManager = src.GetType().GetField("a", flags)?.GetValue(src);
                if (timeManager == null) return;

                var handlerMethods = new List<MethodInfo>();
                foreach (var method in src.GetType().GetMethods(flags))
                {
                    if (method.ReturnType != typeof(void)) continue;
                    var parameters = method.GetParameters();
                    if (parameters.Length != 2
                        || parameters[0].ParameterType != typeof(object)
                        || parameters[1].ParameterType != typeof(EventArgs)) continue;
                    if (method.Name == "a" || method.Name == "b") handlerMethods.Add(method);
                }
                if (handlerMethods.Count == 0) return;

                var handlers = new List<EventHandler>();
                foreach (var handlerMethod in handlerMethods)
                {
                    try
                    {
                        handlers.Add((EventHandler)Delegate.CreateDelegate(
                            typeof(EventHandler), src, handlerMethod));
                    }
                    catch { }
                }
                if (handlers.Count == 0) return;

                foreach (var field in timeManager.GetType().GetFields(flags))
                {
                    if (field.FieldType != typeof(EventHandler)) continue;
                    var existing = (EventHandler)field.GetValue(timeManager);
                    if (existing == null) continue;
                    var updated = existing;
                    foreach (var handler in handlers)
                    {
                        updated = (EventHandler)Delegate.Remove(updated, handler);
                    }
                    if (updated != existing) field.SetValue(timeManager, updated);
                }
            }
            catch (Exception ex)
            {
                PluginLog.Write("Sound detach exception: " + ex.Message);
            }
        }

        public static void Dispose()
        {
            if (disposed) return;
            disposed = true;
            initialized = false;
            ResetScenarioState();
            factory = null;
        }

        private static double ReadWavDurationMs(string path)
        {
            try
            {
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    if (reader.BaseStream.Length < 44) return 500;
                    var riff = Encoding.ASCII.GetString(reader.ReadBytes(4));
                    reader.ReadInt32();
                    var wave = Encoding.ASCII.GetString(reader.ReadBytes(4));
                    if (riff != "RIFF" || wave != "WAVE") return 500;

                    var byteRate = 0;
                    var dataSize = 0;
                    while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
                    {
                        var id = Encoding.ASCII.GetString(reader.ReadBytes(4));
                        var size = reader.ReadInt32();
                        if (id == "fmt " && size >= 16)
                        {
                            reader.ReadInt16();
                            reader.ReadInt16();
                            reader.ReadInt32();
                            byteRate = reader.ReadInt32();
                            reader.ReadInt16();
                            reader.ReadInt16();
                            if (size > 16) reader.BaseStream.Position += size - 16;
                        }
                        else if (id == "data")
                        {
                            dataSize = size;
                            break;
                        }
                        else
                        {
                            reader.BaseStream.Position += size + (size & 1);
                        }
                    }

                    if (byteRate <= 0 || dataSize <= 0) return 500;
                    return dataSize / (double)byteRate * 1000.0;
                }
            }
            catch
            {
                return 500;
            }
        }
    }
}
