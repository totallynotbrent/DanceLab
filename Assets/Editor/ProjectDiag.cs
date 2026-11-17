using System.IO;
using UnityEngine;

namespace DanceLab.EditorTools
{
    // Shared location for editor diagnostics: a `diagnostics/` folder at the
    // project root. Kept out of Assets so Unity never imports the csv output.
    public static class ProjectDiag
    {
        public static string ProjectRoot
        {
            get
            {
                var r = Directory.GetParent(Application.dataPath);
                return r != null ? r.FullName : ".";
            }
        }

        public static string Root
        {
            get
            {
                var dir = Path.Combine(ProjectRoot, "diagnostics");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
    }
}
