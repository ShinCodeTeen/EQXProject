using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace EQX.Core.Helpers
{
    public static class EnumHelpers
    {
        public static string GetDescription(this Enum value, bool isReturnEmpty = false)
        {
            var field = value.GetType().GetField(value.ToString());

            if (field == null)
            {
                if (isReturnEmpty)
                {
                    return string.Empty;
                }
                return value.ToString();
            }

            var attr = field.GetCustomAttribute<DescriptionAttribute>();

            if (isReturnEmpty)
            {
                return attr?.Description ?? string.Empty;
            }
            return attr?.Description ?? value.ToString();
        }
    }
}
