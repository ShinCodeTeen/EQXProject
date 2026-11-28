using EQX.Core.Communication.Modbus;
using EQX.Device.Measurement;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace EQX.DeviceTest
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            IModbusCommunication modbusCommunication = new ModbusTcpCommunication("10.10.10.100", 502);
            Accura2550CMZ3PModule accura2500 = new Accura2550CMZ3PModule(0, "Accura2550", modbusCommunication);

            accura2500.Connect();
            Debug.WriteLine("EnergyReceived = " + accura2500.EnergyReceived);
            Debug.WriteLine("MaxActivePowerTotal = " + accura2500.MaxActivePowerTotal);
            Debug.WriteLine("ABVoltage = " + accura2500.ABVoltage);
            Debug.WriteLine("BCVoltage = " + accura2500.BCVoltage);
            Debug.WriteLine("ACurrent = " + accura2500.ACurrent);
            Debug.WriteLine("BCurrent = " + accura2500.BCurrent);
            Debug.WriteLine("TestDataInt = " + accura2500.TestDataInt);
            Debug.WriteLine("TestDataFloat = " + accura2500.TestDataFloat);
        }
    }
}