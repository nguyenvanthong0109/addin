using Autodesk.Revit.UI;

namespace RevitProjectDataAddin
{
    public static class BVBSButtonManager
    {
        private static PushButton _bvbsButton;

        public static void SetButton(PushButton button) => _bvbsButton = button;

        public static void EnableBVBS(bool enable)
        {
            if (_bvbsButton != null)
                _bvbsButton.Enabled = enable;
        }
    }
}

