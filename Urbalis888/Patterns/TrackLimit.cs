using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Urbalis888.Map;

namespace Urbalis888 {
    public class TrackLimit : SpeedLimit {
        public List<SpeedLimit> trackLimits = new List<SpeedLimit>();
        public SpeedLimit last = SpeedLimit.inf;
        public SpeedLimit current = SpeedLimit.inf;
        public SpeedLimit next = SpeedLimit.inf;
        private double effectiveTrainLength = 0;

        public void Reset()
        {
            trackLimits.Clear();
            last = SpeedLimit.inf;
            current = SpeedLimit.inf;
            next = SpeedLimit.inf;
            effectiveTrainLength = 0;
        }

        /// <summary>从轨旁限速设定重构限速点：永久限速始终有效，临时限速按时间窗生效。</summary>
        public void SyncWayside(IEnumerable<WaysideSpeedLimit> limits, int timeMilliseconds)
        {
            trackLimits.Clear();
            if (limits != null)
            {
                foreach (var limit in limits)
                {
                    if (limit == null || !limit.IsActiveAt(timeMilliseconds)) continue;
                    var item = new SpeedLimit(limit.Limit, limit.Location);
                    if (!trackLimits.Contains(item)) trackLimits.Add(item);
                }
            }
            trackLimits.Sort((x, y) => x.Location.CompareTo(y.Location));
        }

        public void Update(double location) {
            effectiveTrainLength = Config.TrainLength > 0 ? Config.TrainLength : Urbalis888Ats.GetTrainLength();
            if (trackLimits.Count == 0) {
                current = SpeedLimit.inf;
                next = SpeedLimit.inf;
                return;
            }
            int pointer = 0;
            while (pointer < trackLimits.Count && trackLimits[pointer].Location < location) pointer++;
            if (pointer == trackLimits.Count) {
                if (pointer > 1) {
                    last = trackLimits[pointer - 2];
                } else {
                    last = SpeedLimit.inf;
                }
                current = trackLimits[pointer - 1];
                next = SpeedLimit.inf;
            } else {
                if (pointer > 1) {
                    last = trackLimits[pointer - 2];
                } else {
                    last = SpeedLimit.inf;
                }
                if (pointer > 0) {
                    current = trackLimits[pointer - 1];
                } else {
                    current = SpeedLimit.inf;
                }
                next = trackLimits[pointer];
            }
            Copy(next);
        }

        /// <summary>
        /// 只保留当前位置之后的速度限制点，供 openETCS 风格的 CSM/TSM 分离使用。
        /// 当前生效的顶棚限速不包含在内，由 CSM 单独处理。
        /// </summary>
        public TrackLimit FutureOnly(double location)
        {
            var result = new TrackLimit();
            foreach (var limit in trackLimits)
            {
                if (limit == null || limit.Location <= location + 0.001) continue;
                result.trackLimits.Add(new SpeedLimit(limit.Limit, limit.Location));
            }
            return result;
        }

        // 取得当前位置前方真正会造成限速下降的限速点（跳过限速解除点）
        public IEnumerable<SpeedLimit> GetRestrictionPoints(double location)
        {
            for (var i = 0; i < trackLimits.Count; i++)
            {
                var point = trackLimits[i];
                if (point.Location <= location) continue;
                var previousLimit = i > 0 ? trackLimits[i - 1].Limit : Config.LessInf;
                if (point.Limit < previousLimit) yield return point;
            }
        }

        /// <summary>当前位置实际生效的限速（含限速解除后的车长保持；不考虑未来限速点）。</summary>
        public double GetActiveLimit(double location)
        {
            if (trackLimits.Count == 0) return Config.LessInf;
            var activeIndex = -1;
            for (var i = 0; i < trackLimits.Count; i++)
            {
                if (trackLimits[i].Location <= location) activeIndex = i;
                else break;
            }
            if (activeIndex < 0) return Config.LessInf;

            var activeLimit = trackLimits[activeIndex].Limit;
            for (var i = 1; i <= activeIndex; i++)
            {
                if (trackLimits[i].Limit > trackLimits[i - 1].Limit
                    && location < trackLimits[i].Location + effectiveTrainLength)
                {
                    activeLimit = Math.Min(activeLimit, trackLimits[i - 1].Limit);
                }
            }
            return activeLimit;
        }

        // 全量扫描限速点，避免“限速解除点与下一限速点间距小于车长”时漏掉下一限速点
        public override double AtLocation(double location, double idealDecel, double vOffset = 0) {
            if (trackLimits.Count == 0) return Config.LessInf;

            var result = Config.LessInf;
            var activeIndex = -1;
            for (var i = 0; i < trackLimits.Count; i++)
            {
                if (trackLimits[i].Location <= location)
                {
                    activeIndex = i;
                }
                else
                {
                    // 未来限速点：按制动曲线计入允许速度
                    result = Math.Min(result, trackLimits[i].AtLocation(location, idealDecel, vOffset));
                }
            }

            if (activeIndex >= 0)
            {
                result = Math.Min(result, GetActiveLimit(location) + vOffset);
            }

            return result;
        }
    }
}
