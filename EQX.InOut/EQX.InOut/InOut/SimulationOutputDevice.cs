namespace EQX.InOut
{
    public class SimulationOutputDevice<TEnum> : OutputDeviceBase<TEnum> where TEnum : Enum
    {
        public SimulationOutputDevice()
            : base()
        {
            var outputList = Enum.GetNames(typeof(TEnum)).ToList();

            int maxOutputIndex = Enum.GetValues(typeof(TEnum)).Cast<object>().Select(Convert.ToInt32).DefaultIfEmpty(-1).Max(); 
            _outputs = new bool[maxOutputIndex + 1]; 
        }

        protected override bool GetOutput(int index)
        {
            return _outputs[index];
        }

        protected override bool SetOutput(int index, bool value)
        {
            _outputs[index] = value;

            return true;
        }

        private readonly bool[] _outputs;
    }
}