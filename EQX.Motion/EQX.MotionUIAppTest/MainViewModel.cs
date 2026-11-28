using CommunityToolkit.Mvvm.ComponentModel;
using EQX.Core.Motion;
using EQX.Motion.ByVendor.ZMotion;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EQX.MotionUIAppTest
{
    public class MainViewModel : ObservableObject
    {
        public IMotion Motion { get; }

        public MainViewModel()
        {
            MotionMasterZMotion motionMasterZMotion = new MotionMasterZMotion();

            motionMasterZMotion.Connect();

            Motion = new MotionZMotion(0 , "Demo", new MotionZMotionParameter()
            {
                HomeMethod = 33,
                Units = 1000,
                Acceleration = 20000,
                Deceleration = 20000,
                Velocity = 5000,
            })
            {
                MotionMaster = motionMasterZMotion
            };

            Motion.Initialization();
        }
    }
}
