using EQX.Core.Motion;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EQX.Motion
{
    public static class MotionExtensions
    {
        /// <summary>
        /// For simulation purposes only
        public static void SetActualPosition(this IMotion motion, double position)
        {
            if (motion.Status is MotionStatus ms)
            {
                ms.ActualPosition = position;
            }
        }
    }
}
