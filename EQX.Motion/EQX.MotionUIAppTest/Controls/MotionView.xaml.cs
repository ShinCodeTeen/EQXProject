using CommunityToolkit.Mvvm.ComponentModel;
using EQX.Core.Motion;
using EQX.Motion;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using static OpenCvSharp.Stitcher;

namespace EQX.MotionUIAppTest.Controls
{
    /// <summary>
    /// Interaction logic for MotionView.xaml
    /// </summary>
    public partial class MotionView : UserControl
    {
    
        public MotionView()
        {
            _cancellationTokenSource = new CancellationTokenSource();
            InitializeComponent();
            
        }
        private CancellationTokenSource _cancellationTokenSource;
        private void BtnAbsMove_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.MoveAbs(Convert.ToDouble(TxtCmdPos.Text));
        }

        private void BtnDecMove_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.MoveInc(Convert.ToDouble(TxtCmdPos.Text) * -1.0);
        }

        private void BtnIncMove_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.MoveInc(Convert.ToDouble(TxtCmdPos.Text));
        }

        private void JogBtnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.Stop();
        }

        private void JogMinusBtnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.MoveJog(Convert.ToDouble(TxtJogMaxSpeed.Text) , false);
        }

        private void JogPlusBtnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.MoveJog(Convert.ToDouble(TxtJogMaxSpeed.Text), true);
        }

        private void BtnOff_Click(object sender, RoutedEventArgs e)
        {

        }

        private void BtnServoOn_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.MotionOn();
        }

        private void BtnServoOff_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.MotionOff();
        }

        private void BtnAlarmReset_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.AlarmReset();
        }

        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.Stop();
            _cancellationTokenSource.Cancel();
        }

        private void BtnEStop_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.Stop();
        }

        private void BtnMoveOrigin_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            motion.SearchOrigin();
        }

        private void TxtPosisionA_TextChanged(object sender, TextChangedEventArgs e)
        {

        }

        private void BtnRun_Click(object sender, RoutedEventArgs e)
        {
            if (this.DataContext is MotionBase motion == false) return;

            int repeat = Convert.ToInt32(TxtPosisionRepeat.Text);
            int count = 0;

            motion.Parameter.Velocity = 500;

            double positionA = Convert.ToDouble(TxtPosisionA.Text);
            double positionB = Convert.ToDouble(TxtPosisionB.Text);

            TxtCount.Text = "0";

            Task.Run(() =>
            {
                while(count < repeat)
                {
                    motion.MoveAbs(positionA);
                    while (!motion.IsOnPosition(positionA));

                    motion.MoveAbs(positionB);
                    while (!motion.IsOnPosition(positionB)) ;

                    count++;

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        TxtCount.Text = count.ToString();
                    });
                }
            }, _cancellationTokenSource.Token);
        }
  
        private void Count_TextChanged(object sender, TextChangedEventArgs e)
        {
        }
    }
}
