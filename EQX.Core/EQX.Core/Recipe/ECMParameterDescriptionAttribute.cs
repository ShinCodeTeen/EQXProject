using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EQX.Core.Recipe
{
    [AttributeUsage(AttributeTargets.Property)]
    public class ECMParameterDescriptionAttribute : Attribute
    {
        public int Index { get; }

        /// <summary>CIM ECM name, e.g. "REVERSE_STAGE_X_READY_POS"</summary>
        public string Name { get; set; } = "";

        public ECMParameterDescriptionAttribute(int index)
        {
            Index = index;
        }
    }
}
