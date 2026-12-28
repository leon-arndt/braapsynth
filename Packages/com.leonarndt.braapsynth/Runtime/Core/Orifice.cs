using System;

namespace BraapSynth
{
    /// <summary>Gas that squeezes through a small opening, such as a valve or the throttle.</summary>
    internal static class Orifice
    {
        /// <summary>Returns the flow in kilograms per second.</summary>
        /// <param name="difference">Pressure difference between both sides, 0 or more.</param>
        /// <param name="resistance">
        /// How much the difference shrinks for each kilogram per second that flows.
        /// It keeps the calculation calm, even with large steps.
        /// </param>
        public static double Flow(double difference, double pressureBefore, double densityBefore,
                                  double area, double resistance)
        {
            double k = 2 * densityBefore * area * area;
            if (k <= 0 || difference <= 0) return 0;
            double flow = 0.5 * k * (Math.Sqrt(resistance * resistance + 4 * difference / k) - resistance);

            // Gas cannot pass an opening faster than sound.
            double fastest = 0.67 * area * Math.Sqrt(pressureBefore * densityBefore);
            return Math.Min(flow, fastest);
        }
    }
}
