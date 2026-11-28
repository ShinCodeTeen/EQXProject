using EQX.Core.Common;

namespace EQX.Core.Vision.Algorithms
{
    public delegate void ToolRunCallback(string errorMessage, IObjectCollection outputs);

    public interface IVisionTool : IIdentifier, IAsyncRunnable
    {
        string ErrorMessage { get; }
        ToolRunCallback ToolRunFinished { get; set; }

        IObjectCollection Parameters { get; }

        /// <summary>
        /// Including input image
        /// </summary>
        IObjectCollection Inputs { get; }
        IObjectCollection Outputs { get; }

        /// <summary>
        /// Runs this tool synchronously against whatever is currently on its Inputs, without waiting for
        /// the flow. Lets an edit view's "Run" button preview a tool in isolation.
        /// </summary>
        void RunOnCurrentInput();
    }
}