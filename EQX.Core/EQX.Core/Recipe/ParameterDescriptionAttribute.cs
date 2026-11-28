namespace EQX.Core.Recipe
{
    [AttributeUsage(AttributeTargets.Property)]
    public class ParameterDescriptionAttribute : Attribute
    {
        public int Index { get; }

        /// <summary>CIM (RMS) parameter name, e.g. "MOTION_ORIGIN_TIMEOUT"</summary>
        public string Name { get; set; } = "";

        public ParameterDescriptionAttribute(int index)
        {
            Index = index;
        }
    }
}
