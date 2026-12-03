using System.IO;
using UnityEditor;

// TEMPORARY editor helper (Claude): runs Tools/Level 2 Hall Of Odd Even once when the flag file Temp/HGL_build exists
// (or only renders pictures for Temp/HGL_preview). Will be deleted after use.
[InitializeOnLoad]
static class HGL_TempRunner
{
    static HGL_TempRunner()
    {
        File.WriteAllText("Temp/HGL_loaded.txt", System.DateTime.Now.ToString("HH:mm:ss"));
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        bool build = File.Exists("Temp/HGL_build"), preview = File.Exists("Temp/HGL_preview");
        if (!build && !preview) return;
        File.Delete("Temp/HGL_build"); File.Delete("Temp/HGL_preview");
        if (build) Scene4HallGoldenLightBuilder.Build();
        Scene4HallGoldenLightBuilder.Preview();
        File.WriteAllText("Temp/HGL_done.txt", System.DateTime.Now.ToString("HH:mm:ss"));
    }
}
