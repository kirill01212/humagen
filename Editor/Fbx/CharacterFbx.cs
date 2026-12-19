using UnityEditor;
using UnityEditor.Formats.Fbx.Exporter;

namespace PapaNov.Humagen.Editor
{
    // Compiled only when com.unity.formats.fbx 5.0 or newer is installed.
    [InitializeOnLoad]
    static class CharacterFbx
    {
        static CharacterFbx()
        {
            var options = new ExportModelOptions { ExportFormat = ExportFormat.Binary };
            CharacterExport.FbxWriter = (root, path) => ModelExporter.ExportObject(path, root, options);
        }
    }
}
