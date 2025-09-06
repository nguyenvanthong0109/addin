namespace RevitProjectDataAddin
{
    public static class ProjectManager
    {
        public static string SelectedProjectName { get; private set; }

        public static bool HasSelectedProject => !string.IsNullOrEmpty(SelectedProjectName);

        public static void SetProject(string projectName)
        {
            SelectedProjectName = projectName;
            BVBSButtonManager.EnableBVBS(true);
        }

        public static void ClearProject()
        {
            SelectedProjectName = null;
            BVBSButtonManager.EnableBVBS(false);
        }
    }
}

