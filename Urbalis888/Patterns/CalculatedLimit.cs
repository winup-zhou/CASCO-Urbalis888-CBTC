using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;


namespace Urbalis888 {
    public class CalculatedLimit {

        public SpeedLimit NextLimit = new SpeedLimit();
        public double CurrentTarget;

        public CalculatedLimit(SpeedLimit limit, double target) {
            this.NextLimit = limit;
            this.CurrentTarget = target;
        }

        public static CalculatedLimit Calculate(double location, double idealdecel, double voffset, params SpeedLimit[] limits) {
            if (limits == null || limits.Length == 0) return new CalculatedLimit(SpeedLimit.inf, Config.LessInf);

            double currentTarget = Config.LessInf;
            foreach (var limit in limits) {
                currentTarget = Math.Min(currentTarget, limit.AtLocation(location, idealdecel, voffset));
            }

            // 目标点取“更严格”的实际限速点：
            // 在所有前方限速点/停车点中，选当前速度下按制动曲线允许速度最低的点；
            // 允许速度相同时取更近的点。限速解除点不参与目标显示。
            SpeedLimit bestTarget = null;
            double bestAllowed = double.PositiveInfinity;
            void Consider(SpeedLimit candidate)
            {
                if (candidate == null) return;
                if (candidate.Location <= location + 0.001) return;
                var allowed = candidate.AtLocation(location, idealdecel, voffset);
                if (bestTarget == null
                    || allowed < bestAllowed - 1e-6
                    || (Math.Abs(allowed - bestAllowed) <= 1e-6 && candidate.Location < bestTarget.Location))
                {
                    bestTarget = new SpeedLimit(candidate.Limit, candidate.Location);
                    bestAllowed = allowed;
                }
            }

            foreach (var limit in limits)
            {
                if (limit is TrackLimit trackLimit)
                {
                    var activeLimit = trackLimit.GetActiveLimit(location);
                    foreach (var point in trackLimit.GetRestrictionPoints(location))
                    {
                        // 只把比当前实际生效限速更低的点作为目标（避免显示限速解除后的较高限速点）
                        if (point.Limit < activeLimit) Consider(point);
                    }
                }
                else
                {
                    Consider(limit);
                }
            }

            SpeedLimit nextLimit = bestTarget ?? SpeedLimit.inf;
            return new CalculatedLimit(nextLimit, currentTarget);
        }
    }
}
