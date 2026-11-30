#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

namespace VRRavanhatta.Editor
{
    /// <summary>
    /// Injects Meta Quest optical hand-tracking permissions and V2 high-frequency metadata into
    /// the generated AndroidManifest.xml so standalone Quest builds track bare hands without controllers.
    /// </summary>
    public class QuestHandTrackingManifestPostProcessor : IPostGenerateGradleAndroidProject
    {
        private const string AndroidXmlNs = "http://schemas.android.com/apk/res/android";

        public int callbackOrder => 10050;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            InjectHandTrackingManifestEntries(manifestPath);
            ApplyLowMemoryGradleProperties(path);
        }

        public static void ApplyLowMemoryGradleProperties(string unityLibraryPath)
        {
            if (string.IsNullOrEmpty(unityLibraryPath)) return;
            DirectoryInfo parent = Directory.GetParent(unityLibraryPath);
            if (parent == null) return;
            string gradlePropsPath = Path.Combine(parent.FullName, "gradle.properties");
            if (!File.Exists(gradlePropsPath)) return;

            string text = File.ReadAllText(gradlePropsPath);
            text = text.Replace("org.gradle.jvmargs=-Xmx4096M", "org.gradle.jvmargs=-Xmx2048M")
                       .Replace("org.gradle.jvmargs=-Xmx4096m", "org.gradle.jvmargs=-Xmx2048M")
                       .Replace("org.gradle.parallel=true", "org.gradle.parallel=false");
            if (!text.Contains("org.gradle.workers.max="))
            {
                text += "\norg.gradle.workers.max=2\n";
            }
            if (!text.Contains("org.gradle.daemon="))
            {
                text += "org.gradle.daemon=false\n";
            }
            File.WriteAllText(gradlePropsPath, text);
            Debug.Log("[QuestHandTrackingManifest] Applied 8GB-safe gradle.properties (-Xmx2048M, parallel=false, workers.max=2, daemon=false).");
        }

        public static void InjectHandTrackingManifestEntries(string manifestPath)
        {
            if (string.IsNullOrEmpty(manifestPath) || !File.Exists(manifestPath))
            {
                Debug.LogWarning($"[QuestHandTrackingManifest] Manifest not found: {manifestPath}");
                return;
            }

            var doc = new XmlDocument();
            doc.Load(manifestPath);

            XmlNode manifestNode = doc.SelectSingleNode("/manifest");
            XmlNode appNode = doc.SelectSingleNode("/manifest/application");
            if (manifestNode == null || appNode == null)
            {
                Debug.LogWarning($"[QuestHandTrackingManifest] Missing <manifest> or <application> in {manifestPath}");
                return;
            }

            UpsertAndroidTag(doc, manifestNode, "uses-permission", "com.oculus.permission.HAND_TRACKING", null, null);
            UpsertAndroidTag(doc, manifestNode, "uses-feature", "oculus.software.handtracking", "required", "false");

            UpsertAndroidTag(doc, appNode, "meta-data", "com.oculus.handtracking.frequency", "value", "MAX");
            UpsertAndroidTag(doc, appNode, "meta-data", "com.oculus.handtracking.version", "value", "V2.0");
            UpsertAndroidTag(doc, appNode, "meta-data", "com.oculus.handtracking.optimize_for_microgestures", "value", "false");

            doc.Save(manifestPath);
            Debug.Log("[QuestHandTrackingManifest] Injected Quest V2.0 MAX-frequency bare-hand tracking manifest entries.");
        }

        private static void UpsertAndroidTag(
            XmlDocument doc,
            XmlNode parent,
            string tagName,
            string androidNameValue,
            string extraAttrLocalName,
            string extraAttrValue)
        {
            XmlElement match = null;
            foreach (XmlNode child in parent.ChildNodes)
            {
                if (child.NodeType != XmlNodeType.Element || child.Name != tagName) continue;
                var el = (XmlElement)child;
                string existing = el.GetAttribute("name", AndroidXmlNs);
                if (string.IsNullOrEmpty(existing)) existing = el.GetAttribute("android:name");
                if (existing == androidNameValue)
                {
                    match = el;
                    break;
                }
            }

            if (match == null)
            {
                match = doc.CreateElement(tagName);
                parent.AppendChild(match);
            }

            match.SetAttribute("name", AndroidXmlNs, androidNameValue);
            if (!string.IsNullOrEmpty(extraAttrLocalName) && extraAttrValue != null)
            {
                match.SetAttribute(extraAttrLocalName, AndroidXmlNs, extraAttrValue);
            }
        }
    }
}
#endif
