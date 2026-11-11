#if UNITY_ANDROID
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEditor.Build;

public class AndroidLibraryNamespaces : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 0;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        // Rewrite only Unity's generated copy; NativeShare uses the original AAR package.
        string aarPath = Path.Combine(path, "libs", "SimpleFileBrowser.aar");
        if (!File.Exists(aarPath))
            return;

        using (ZipArchive archive = ZipFile.Open(aarPath, ZipArchiveMode.Update))
        {
            ZipArchiveEntry entry = archive.GetEntry("AndroidManifest.xml");
            if (entry == null)
                throw new BuildFailedException("SimpleFileBrowser.aar has no AndroidManifest.xml.");

            XDocument manifest;
            using (Stream stream = entry.Open())
                manifest = XDocument.Load(stream);

            XElement root = manifest.Root;
            string package = (string)root?.Attribute("package");
            if (package == "com.yasirkula.unity.simplefilebrowser")
                return;
            if (package != "com.yasirkula.unity")
                throw new BuildFailedException("Unexpected SimpleFileBrowser manifest package: " + package);

            // This resource-free AAR has no manifest components whose names depend on its package.
            if (archive.Entries.Any(e => e.FullName.StartsWith("res/", StringComparison.Ordinal) ||
                                         e.FullName == "R.txt") ||
                root.Descendants().Any(e => e.Name.LocalName == "activity" ||
                                            e.Name.LocalName == "activity-alias" ||
                                            e.Name.LocalName == "service" ||
                                            e.Name.LocalName == "receiver" ||
                                            e.Name.LocalName == "provider"))
                throw new BuildFailedException("SimpleFileBrowser.aar has changed; review its namespace workaround.");

            root.SetAttributeValue("package", "com.yasirkula.unity.simplefilebrowser");
            entry.Delete();
            using (Stream stream = archive.CreateEntry("AndroidManifest.xml").Open())
                manifest.Save(stream);
        }
    }
}
#endif
